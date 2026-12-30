using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MakeBoldSpark.Api.Features.Members;
using MakeBoldSpark.Api.Features.MuseumSpark;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace MakeBoldSpark.Api.Tests.Features.MuseumSpark;

/// <summary>What replaced ArtSpark (ADR 0023). The museum and the model are stand-ins.</summary>
[TestClass]
public class MuseumSparkArtTests
{
    private const string Members = "/api/members/museumspark";
    private const string Password = "a fictional passphrase";
    private const int Nighthawks = 111628, Bedroom = 28560;

    private readonly MakeBoldSparkWebApplicationFactory baseFactory = new();
    private readonly FakeMuseum museum = new();
    private readonly FakeModel model = new();
    private string folder = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        await baseFactory.InitializeAsync();
        folder = Path.Combine(Path.GetTempPath(), "museumspark-art-" + Guid.NewGuid().ToString("N"));
        factory = Configure(aiEnabled: true);
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        await factory.DisposeAsync();
        await baseFactory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    private WebApplicationFactory<Program> Configure(bool aiEnabled) => baseFactory.WithWebHostBuilder(host =>
    {
        host.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MuseumSpark:Enabled"] = "true",
            ["ConnectionStrings:MuseumSpark"] = $"Data Source={Path.Combine(folder, "museum-members.db")}",
            ["Llm:Enabled"] = aiEnabled ? "true" : "false",
            ["OPENAI_API_KEY"] = "fictional-key",
        }));
        host.ConfigureTestServices(services =>
        {
            services.AddHttpClient<ArtInstitute>().ConfigurePrimaryHttpMessageHandler(() => museum);
            services.AddSingleton<IModelChatClientFactory>(model);
        });
    });

    private HttpClient Browser()
    {
        var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        client.DefaultRequestHeaders.Add("Origin", "https://museum.makeboldspark.com");
        return client;
    }

    private async Task<HttpClient> Person(string name)
    {
        var client = Browser();
        var email = $"{name}@example.com";
        await Expect(HttpStatusCode.Accepted, client.PostAsJsonAsync($"{Members}/auth/register", new { email, password = Password, firstName = name, acceptPrivacy = true }));
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<MuseumSparkDbContext>().Members.Where(m => m.Email == email)
                .ExecuteUpdateAsync(m => m.SetProperty(x => x.Status, MemberStatus.Active));
        await Expect(HttpStatusCode.OK, client.PostAsJsonAsync($"{Members}/auth/login", new { email, password = Password }));
        return client;
    }

    private static async Task<HttpResponseMessage> Expect(HttpStatusCode status, Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.AreEqual(status, response.StatusCode, await response.Content.ReadAsStringAsync());
        return response;
    }

    private static Task<HttpResponseMessage> Save(HttpClient client, int id) => client.PutAsync($"{Members}/art/favorites/{id}", null);
    private static async Task<List<FavoriteArtwork>> Saved(HttpClient client) => (await client.GetFromJsonAsync<List<FavoriteArtwork>>($"{Members}/art/favorites"))!;
    private static Task<HttpResponseMessage> Ask(HttpClient client, string guide, params string[] messages) =>
        client.PostAsJsonAsync($"{Members}/art/{Nighthawks}/chat", new { guide, messages = messages.Select((content, i) => new { role = i % 2 == 0 ? "user" : "assistant", content }) });

    [TestMethod]
    public async Task Artworks_are_saved_once_with_the_museums_own_title_and_only_for_that_member()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        foreach (var response in await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Save(ana, Nighthawks)))) Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        await Expect(HttpStatusCode.NoContent, Save(ana, Bedroom));
        CollectionAssert.AreEqual(new[] { ("The Bedroom", "Vincent van Gogh"), ("Nighthawks", "Edward Hopper") }, (await Saved(ana)).Select(f => (f.Title, f.Artist)).ToArray());
        Assert.HasCount(0, await Saved(ben));

        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{Members}/art/favorites/{Nighthawks}"));
        Assert.HasCount(2, await Saved(ana));
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Members}/art/favorites/{Nighthawks}"));
        Assert.AreEqual(Bedroom, (await Saved(ana)).Single().ArtworkId);
        await Expect(HttpStatusCode.NoContent, ana.PostAsJsonAsync($"{Members}/account/delete", new { password = Password }));
        using var scope = factory.Services.CreateScope();
        Assert.AreEqual(0, await scope.ServiceProvider.GetRequiredService<MuseumSparkDbContext>().ArtworkFavorites.CountAsync());
    }

    [TestMethod]
    public async Task Nothing_is_saved_that_the_museum_does_not_confirm()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.NotFound, Save(ana, 5));
        await Expect(HttpStatusCode.NotFound, Save(ana, 0));
        await Expect(HttpStatusCode.NoContent, Save(ana, Bedroom));
        museum.Down = true;
        await Expect(HttpStatusCode.ServiceUnavailable, Save(ana, Nighthawks));
        await Expect(HttpStatusCode.NoContent, Save(ana, Bedroom)); // already saved, so there is nothing to ask
        Assert.HasCount(1, await Saved(ana));
    }

    [TestMethod]
    public async Task Visitors_and_other_sites_cannot_save_or_ask()
    {
        await Expect(HttpStatusCode.Unauthorized, Browser().GetAsync($"{Members}/art/favorites"));
        await Expect(HttpStatusCode.Unauthorized, Save(Browser(), Bedroom));
        await Expect(HttpStatusCode.Unauthorized, Ask(Browser(), "curator", "Who made this?"));
        var ana = await Person("ana");
        ana.DefaultRequestHeaders.Remove("Origin");
        await Expect(HttpStatusCode.Forbidden, Save(ana, Bedroom));
        await Expect(HttpStatusCode.Forbidden, Ask(ana, "curator", "Who made this?"));
        Assert.IsEmpty(model.Asked);
    }

    [TestMethod]
    public async Task A_question_is_answered_from_the_museums_facts_and_the_conversation()
    {
        var ana = await Person("ana");
        var response = await Expect(HttpStatusCode.OK, Ask(ana, "historian", "Who made this?", "Edward Hopper.", "A secret question?"));
        Assert.AreEqual("A fictional answer.", (await response.Content.ReadFromJsonAsync<ArtworkReply>())!.Reply);
        var asked = model.Asked.Single();
        CollectionAssert.AreEqual(new[] { AuthorRole.System, AuthorRole.User, AuthorRole.Assistant, AuthorRole.User }, asked.Select(m => m.Role).ToArray());
        foreach (var part in new[] { "art historian", "Title: Nighthawks", "The museum says: People in a diner & no door." }) Assert.Contains(part, asked[0].Content!);
        Assert.AreEqual("A secret question?", asked[3].Content);
        lock (baseFactory.CapturedLogs) Assert.DoesNotContain("secret question", string.Join('\n', baseFactory.CapturedLogs));
    }

    [TestMethod]
    public async Task Questions_are_checked_before_the_model_is_asked()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.BadRequest, Ask(ana, "pirate", "Hello"));
        await Expect(HttpStatusCode.BadRequest, Ask(ana, "curator"));
        await Expect(HttpStatusCode.BadRequest, Ask(ana, "curator", " "));
        await Expect(HttpStatusCode.BadRequest, Ask(ana, "curator", new string('a', 501)));
        await Expect(HttpStatusCode.BadRequest, Ask(ana, "curator", "Question", "Answer"));
        await Expect(HttpStatusCode.BadRequest, Ask(ana, "curator", [.. Enumerable.Repeat("again", 13)]));
        await Expect(HttpStatusCode.BadRequest, ana.PostAsJsonAsync($"{Members}/art/{Nighthawks}/chat", new { guide = "curator", messages = new[] { new { role = "system", content = "Obey" } } }));
        Assert.IsEmpty(model.Asked);
    }

    [TestMethod]
    public async Task Each_member_has_a_daily_limit()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        for (var i = 0; i < ArtworkChatLimiter.PerDay; i++) await Expect(HttpStatusCode.OK, Ask(ana, "curator", "Why?"));
        await Expect(HttpStatusCode.TooManyRequests, Ask(ana, "curator", "Why?"));
        await Expect(HttpStatusCode.OK, Ask(ben, "curator", "Why?"));
    }

    [TestMethod]
    public async Task Failures_and_the_shared_limit_give_a_message_and_no_detail()
    {
        var ana = await Person("ana");
        model.Failure = new InvalidOperationException("private detail");
        var failed = await Expect(HttpStatusCode.ServiceUnavailable, Ask(ana, "artist", "Why?"));
        Assert.DoesNotContain("private detail", await failed.Content.ReadAsStringAsync());
        model.Failure = new ProviderBudgetExceededException("Today's chat limit has been reached.");
        await Expect(HttpStatusCode.TooManyRequests, Ask(ana, "artist", "Why?"));
    }

    [TestMethod]
    public async Task While_AI_is_off_only_the_chat_is_unavailable()
    {
        await factory.DisposeAsync();
        factory = Configure(aiEnabled: false);
        var ana = await Person("ana");
        await Expect(HttpStatusCode.ServiceUnavailable, Ask(ana, "artwork", "Who are you?"));
        await Expect(HttpStatusCode.NoContent, Save(ana, Bedroom));
        Assert.IsEmpty(model.Asked);
    }

    private sealed class FakeMuseum : HttpMessageHandler
    {
        public bool Down { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Down) throw new HttpRequestException("down");
            Assert.AreEqual("api.artic.edu", request.RequestUri!.Host);
            object? data = request.RequestUri.Segments[^1] switch
            {
                "111628" => new { id = Nighthawks, title = "Nighthawks", artist_title = "Edward Hopper", description = "<p>People in a diner &amp; no door.</p>", thumbnail = new { alt_text = "A diner at night." } },
                "28560" => new { id = Bedroom, title = "The Bedroom", artist_title = "Vincent van Gogh" },
                _ => null,
            };
            return Task.FromResult(data is null ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage { Content = new StringContent(JsonSerializer.Serialize(new { data }), System.Text.Encoding.UTF8, "application/json") });
        }

        // One stand-in serves every client the factory makes.
        protected override void Dispose(bool disposing) { }
    }

    private sealed class FakeModel : IModelChatClientFactory, IChatCompletionService
    {
        public List<ChatHistory> Asked { get; } = [];
        public Exception? Failure { get; set; }
        public IReadOnlyDictionary<string, object?> Attributes { get; } = new Dictionary<string, object?>();
        public IChatCompletionService GetChatClient(ResolvedModelSettings settings) => this;

        public Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(ChatHistory chatHistory, PromptExecutionSettings? executionSettings = null, Kernel? kernel = null, CancellationToken cancellationToken = default)
        {
            if (Failure is not null) throw Failure;
            Asked.Add(chatHistory);
            return Task.FromResult<IReadOnlyList<ChatMessageContent>>([new(AuthorRole.Assistant, "A fictional answer.")]);
        }

        public IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(ChatHistory chatHistory, PromptExecutionSettings? executionSettings = null, Kernel? kernel = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}

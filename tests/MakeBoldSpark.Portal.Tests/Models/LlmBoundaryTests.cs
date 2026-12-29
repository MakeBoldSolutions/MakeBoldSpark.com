using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using MakeBoldSpark.Api.Features.Llm;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public sealed class LlmBoundaryTests
{
    [TestMethod]
    public async Task Endpoint_RejectsAnonymousAndWrongScope_AndKeepsModelSettingsOnTheBackend()
    {
        OpenAIPromptExecutionSettings? observed = null;
        var completion = new Mock<IChatCompletionService>();
        completion.Setup(service => service.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(), It.IsAny<Kernel>(), It.IsAny<CancellationToken>()))
            .Callback<ChatHistory, PromptExecutionSettings?, Kernel?, CancellationToken>((_, settings, _, _) => observed = (OpenAIPromptExecutionSettings?)settings)
            .ReturnsAsync((IReadOnlyList<ChatMessageContent>)[new(AuthorRole.Assistant, "Synthetic backend reply")]);
        var modelFactory = new Mock<IModelChatClientFactory>();
        modelFactory.Setup(factory => factory.GetChatClient(It.IsAny<PromptSpark.Domain.Models.OpenAI.ResolvedModelSettings>())).Returns(completion.Object);
        using var factory = new PortalWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:Enabled"] = "true", ["OPENAI_API_KEY"] = "synthetic-backend-only-key",
                ["OpenAI:Profiles:PromptSparkChat:Model"] = "gpt-6-luna"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IModelChatClientFactory>(); services.AddSingleton(modelFactory.Object);
            });
        });
        using var client = factory.CreateClient();
        var body = new { systemPrompt = "Synthetic", messages = new[] { new { role = "user", content = "Hello" } }, model = "caller-must-not-select-this-model" };
        using (var anonymous = await client.PostAsJsonAsync("/api/integrations/llm/v1/chat", body)) anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Jwt("different.scope"));
        using (var wrong = await client.PostAsJsonAsync("/api/integrations/llm/v1/chat", body)) wrong.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Jwt("openid llm.invoke"));
        using var success = await client.PostAsJsonAsync("/api/integrations/llm/v1/chat", body);
        success.StatusCode.Should().Be(HttpStatusCode.OK);
        observed!.ModelId.Should().Be("gpt-6-luna"); observed.MaxTokens.Should().Be(512); observed.Store.Should().BeFalse();
        var result = await success.Content.ReadFromJsonAsync<LlmChatResponse>(); result!.Content.Should().Be("Synthetic backend reply");
        completion.Verify(service => service.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(), It.IsAny<Kernel>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task ProviderBudget_BoundsConcurrencyAndDailyCalls_AndResetsAtTheNextUtcDay()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Llm:Enabled"] = "true", ["Llm:DailyRequestLimit"] = "2" }).Build();
        var clock = new TestClock(); var budget = new ProviderExecutionBudget(configuration, clock);
        using var first = await budget.EnterAsync(default); using var second = await budget.EnterAsync(default);
        Func<Task> concurrent = async () => { using var _ = await budget.EnterAsync(default); };
        await concurrent.Should().ThrowAsync<ProviderBudgetExceededException>();
        first.Dispose(); await concurrent.Should().ThrowAsync<ProviderBudgetExceededException>();
        clock.Today = clock.Today.AddDays(1);
        using var tomorrow = await budget.EnterAsync(default);
    }

    [TestMethod]
    public async Task ConversationLimit_StopsCharacterCallsOnly_AndResetsAtTheNextUtcDay()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Llm:Enabled"] = "true" }).Build();
        var clock = new TestClock(); var budget = new ProviderExecutionBudget(configuration, clock);
        for (var call = 0; call < 20; call++) (await budget.EnterAsync(default, conversation: true)).Dispose();
        Func<Task> character = async () => (await budget.EnterAsync(default, conversation: true)).Dispose();
        Func<Task> other = async () => (await budget.EnterAsync(default)).Dispose();
        await character.Should().ThrowAsync<ProviderBudgetExceededException>().WithMessage("*tomorrow*");
        for (var call = 0; call < 180; call++) await other.Should().NotThrowAsync("a refused call must release its slot and the rest of the daily limit stays available");
        await other.Should().ThrowAsync<ProviderBudgetExceededException>();
        clock.Today = clock.Today.AddDays(1);
        await character.Should().NotThrowAsync();
    }

    /// <summary>Uses the host's real registration: an unregistered client name would silently have no limit.</summary>
    [TestMethod]
    public async Task ConversationProfile_IsLimitedThroughTheRegisteredClient()
    {
        using var factory = new PortalWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:Enabled"] = "true", ["Llm:DailyConversationLimit"] = "0", ["OPENAI_API_KEY"] = "synthetic-key", ["OPENAI_URL"] = "http://127.0.0.1:9/v1"
            })));
        var settings = factory.Services.GetRequiredService<IModelProfileResolver>().Resolve(PromptSpark.Domain.Models.OpenAI.ModelProfiles.Conversation);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic");
        Func<Task> call = async () => await factory.Services.GetRequiredService<IModelChatClientFactory>().GetChatClient(settings)
            .GetChatMessageContentsAsync(history, OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings));
        await call.Should().ThrowAsync<ProviderBudgetExceededException>();
    }

    /// <summary>The key must keep working past a day, stop when it expires or is removed, and open nothing else.</summary>
    [TestMethod]
    public async Task ServiceKey_OpensOnlyTheLlmEndpoints_UntilItExpiresOrIsRemoved()
    {
        var key = ServiceKey.Generate(); var clock = new TestClock();
        using var factory = new PortalWebApplicationFactory().WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Llm:ServiceKeys:0:Name"] = "other", ["Llm:ServiceKeys:0:Hash"] = "not-a-hash",
                ["Llm:ServiceKeys:1:Name"] = "demo", ["Llm:ServiceKeys:1:Hash"] = ServiceKey.HashOf(key),
                ["Llm:ServiceKeys:1:ExpiresAt"] = clock.Today.AddDays(90).ToString("O")
            }));
            builder.ConfigureTestServices(services => { services.RemoveAll<TimeProvider>(); services.AddSingleton<TimeProvider>(clock); });
        });
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        async Task<HttpStatusCode> Chat(string bearer, string path = "/api/integrations/llm/v1/chat")
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", bearer);
            using var response = await client.PostAsJsonAsync(path, new { prompt = "", systemPrompt = "Synthetic", messages = Array.Empty<object>() });
            return response.StatusCode;
        }

        // An accepted caller reaches request validation.
        (await Chat(key)).Should().Be(HttpStatusCode.BadRequest);
        (await Chat(key, "/api/integrations/llm/v1/recipe")).Should().Be(HttpStatusCode.BadRequest);
        (await Chat(ServiceKey.Generate())).Should().Be(HttpStatusCode.Unauthorized);
        (await Chat(ServiceKey.HashOf(key))).Should().Be(HttpStatusCode.Unauthorized, "the stored hash is not a credential");
        client.DefaultRequestHeaders.Authorization = new("Bearer", key);
        foreach (var path in new[] { "/api/admin/health/deep", "/PromptSpark" })
        {
            using var other = await client.GetAsync(path);
            other.StatusCode.Should().BeOneOf([HttpStatusCode.Unauthorized, HttpStatusCode.Redirect], path);
        }
        using (var write = await client.DeleteAsync("/api/webcms/websites/1")) write.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        clock.Today = clock.Today.AddDays(89);
        (await Chat(key)).Should().Be(HttpStatusCode.BadRequest);
        clock.Today = clock.Today.AddDays(1);
        (await Chat(key)).Should().Be(HttpStatusCode.Unauthorized);
        factory.Services.GetRequiredService<IConfiguration>()["Llm:ServiceKeys:1:ExpiresAt"] = null;
        (await Chat(key)).Should().Be(HttpStatusCode.BadRequest, "a key without an expiry date keeps working");
        factory.Services.GetRequiredService<IConfiguration>()["Llm:ServiceKeys:1:Hash"] = "";
        (await Chat(key)).Should().Be(HttpStatusCode.Unauthorized);
    }

    private static string Jwt(string scope) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        claims: [new Claim("sub", "offline-integration"), new Claim("scope", scope)], expires: DateTime.UtcNow.AddMinutes(5),
        signingCredentials: new SigningCredentials(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(
            "synthetic-portal-signing-key-with-at-least-32-characters")), SecurityAlgorithms.HmacSha256)));
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Today = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Today;
    }
}

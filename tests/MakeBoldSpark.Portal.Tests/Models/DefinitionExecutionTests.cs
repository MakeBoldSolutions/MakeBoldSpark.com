using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class DefinitionExecutionTests
{
    [TestMethod]
    [DataRow("gpt-6-luna", "none")]
    [DataRow("gpt-6-luna", "low")]
    public async Task DefinitionSettings_SelectWireAndFreshProviderSnapshot(string model, string effort)
    {
        using var fixture = await DefinitionFixture.Create();
        fixture.Definition.Model = model; fixture.Definition.ReasoningEffort = effort; fixture.Definition.Temperature = "0";
        await fixture.Context.SaveChangesAsync();
        var result = await fixture.Service.UpdateGPTResponse(fixture.Response);
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        body.RootElement.GetProperty("model").GetString().Should().Be(model);
        body.RootElement.GetProperty("max_completion_tokens").GetInt32().Should().Be(4096);
        result.Model.Should().Be("provider-test-model");
        result.RequestedModel.Should().Be(model);
        result.EffectiveReasoningEffort.Should().Be(effort);
        result.SystemResponse.Should().Be("Synthetic answer");
        fixture.Transport.Attempts.Should().Be(1);
    }

    [TestMethod]
    [DataRow(503, "stop", "Synthetic answer", null)]
    [DataRow(200, "length", "partial", null)]
    [DataRow(200, "stop", "", "refused")]
    public async Task FailedRegeneration_DoesNotRelabelOldOutputOrUsage(int status, string finish, string text, string? refusal)
    {
        using var fixture = await DefinitionFixture.Create();
        fixture.Definition.Model = "gpt-6-luna";
        await fixture.Context.SaveChangesAsync();
        fixture.Transport.Status = (HttpStatusCode)status;
        fixture.Transport.Finish = finish; fixture.Transport.Text = text; fixture.Transport.Refusal = refusal;
        var before = JsonSerializer.Serialize(fixture.Response);
        Func<Task> generate = async () => await fixture.Service.UpdateGPTResponse(fixture.Response);
        await generate.Should().ThrowAsync<Exception>();
        JsonSerializer.Serialize(fixture.Response).Should().Be(before);
        fixture.Transport.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task GenericJson_UsesJsonObjectAndRejectsMalformedBeforeMutation()
    {
        using var fixture = await DefinitionFixture.Create();
        fixture.Definition.OutputType = OutputType.JSON; await fixture.Context.SaveChangesAsync();
        fixture.Transport.Text = "not JSON";
        Func<Task> generate = async () => await fixture.Service.UpdateGPTResponse(fixture.Response);
        await generate.Should().ThrowAsync<Exception>();
        using var body = JsonDocument.Parse(fixture.Transport.Body!);
        body.RootElement.GetProperty("response_format").GetProperty("type").GetString().Should().Be("json_object");
        body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString().Should().Contain("JSON");
        fixture.Response.Model.Should().Be("historical-model");
    }

    [TestMethod]
    public async Task CancelledLateProviderResult_DoesNotChangeSnapshot()
    {
        using var fixture = await DefinitionFixture.Create();
        using var cancellation = new CancellationTokenSource();
        fixture.Transport.BeforeReturn = cancellation.Cancel;
        Func<Task> generate = async () => await fixture.Service.UpdateGPTResponse(fixture.Response, cancellation.Token);
        await generate.Should().ThrowAsync<OperationCanceledException>();
        fixture.Response.SystemResponse.Should().Be("old answer");
        fixture.Response.Model.Should().Be("historical-model");
        fixture.Transport.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task CancelledImmediatelyBeforePersistence_DoesNotSaveOrLeaveNewSnapshotTracked()
    {
        using var cancellation = new CancellationTokenSource();
        using var fixture = await DefinitionFixture.Create(new CancelOnCompletionLogger(cancellation));
        var prompt = new GPTUserPrompt { UserPrompt = "Synthetic user" };
        fixture.Context.Chats.Add(prompt);
        await fixture.Context.SaveChangesAsync();
        fixture.Response.Response = prompt;
        fixture.Response.Definition = fixture.Definition;
        fixture.Response.ResponseId = prompt.Id;
        fixture.Context.DefinitionResponses.Add(fixture.Response);
        await fixture.Context.SaveChangesAsync();
        Func<Task> regenerate = async () => await fixture.Service.RefreshUserPromptResponses(prompt.ToDto(), cancellation.Token);
        await regenerate.Should().ThrowAsync<OperationCanceledException>();
        // A later SaveChanges in this scope must not persist the cancelled completion either.
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var stored = await fixture.Context.DefinitionResponses.SingleAsync();
        stored.SystemResponse.Should().Be("old answer");
        stored.Model.Should().Be("historical-model");
        stored.TotalTokens.Should().Be(99);
    }

    private sealed class CancelOnCompletionLogger(CancellationTokenSource cancellation) : Microsoft.Extensions.Logging.ILogger<OpenAIChatCompletionService>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel level) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel level, Microsoft.Extensions.Logging.EventId id, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter) => cancellation.Cancel();
    }
}

internal sealed class DefinitionFixture : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;
    public GPTDbContext Context { get; }
    public GPTDefinition Definition { get; }
    public GPTDefinitionResponse Response { get; }
    public DefinitionTransport Transport { get; } = new();
    public OpenAIChatCompletionService Service { get; }

    private DefinitionFixture(SqliteConnection connection, Microsoft.Extensions.Logging.ILogger<OpenAIChatCompletionService>? logger)
    {
        _connection = connection;
        Context = new GPTDbContext(new DbContextOptionsBuilder<GPTDbContext>().UseSqlite(connection).Options);
        Definition = new GPTDefinition { GPTName = "Synthetic", Model = "", Temperature = "", Prompt = "Synthetic system", DefinitionId = 8 };
        // Detached historical snapshot avoids serializing navigation cycles.
        Response = new GPTDefinitionResponse { DefinitionId = 8, Model = "historical-model", SystemResponse = "old answer", TotalTokens = 99, UserPrompt = "Synthetic user" };
        _client = new HttpClient(Transport);
        var httpFactory = new Mock<IHttpClientFactory>(); httpFactory.Setup(x => x.CreateClient("HttpClientService")).Returns(_client);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OPENAI_API_KEY"] = "synthetic-key" }).Build();
        Service = new OpenAIChatCompletionService(httpFactory.Object, configuration, Context,
            logger ?? NullLogger<OpenAIChatCompletionService>.Instance, new ModelProfileResolver(configuration));
    }

    public static async Task<DefinitionFixture> Create(Microsoft.Extensions.Logging.ILogger<OpenAIChatCompletionService>? logger = null)
    {
        var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        var fixture = new DefinitionFixture(connection, logger);
        await fixture.Context.Database.EnsureCreatedAsync();
        fixture.Context.Definitions.Add(fixture.Definition); await fixture.Context.SaveChangesAsync();
        return fixture;
    }
    public void Dispose() { Context.Dispose(); _client.Dispose(); _connection.Dispose(); }
}

internal sealed class DefinitionTransport : HttpMessageHandler
{
    public string? Body { get; private set; }
    public int Attempts { get; private set; }
    public string Text { get; set; } = "Synthetic answer";
    public string Finish { get; set; } = "stop";
    public string? Refusal { get; set; }
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public Action? BeforeReturn { get; set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Attempts++; Body = await request.Content!.ReadAsStringAsync(ct);
        BeforeReturn?.Invoke();
        return new HttpResponseMessage(Status) { Content = new StringContent(JsonSerializer.Serialize(new
        {
            model = "provider-test-model", choices = new[] { new { message = new { role = "assistant", content = Text, refusal = Refusal }, finish_reason = Finish } },
            usage = new { prompt_tokens = 2, completion_tokens = 3, total_tokens = 5 }
        }), Encoding.UTF8, "application/json") };
    }
}

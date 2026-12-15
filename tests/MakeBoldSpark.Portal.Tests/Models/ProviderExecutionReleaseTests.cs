using System.Net;
using System.Text;
using MakeBoldSpark.Api.Features.Llm;
using Microsoft.Extensions.Configuration;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

/// <summary>Sequential calls through the real SDK must return their concurrency slot when they end.</summary>
[TestClass]
public sealed class ProviderExecutionReleaseTests
{
    private const string Reply = """{"id":"x","object":"chat.completion","created":1,"model":"synthetic","choices":[{"index":0,"message":{"role":"assistant","content":"Hello"},"finish_reason":"stop"}],"usage":{"prompt_tokens":1,"completion_tokens":1,"total_tokens":2}}""";
    private const string Events = """
        data: {"id":"x","object":"chat.completion.chunk","created":1,"model":"synthetic","choices":[{"index":0,"delta":{"role":"assistant","content":"Hello"},"finish_reason":null}]}

        data: {"id":"x","object":"chat.completion.chunk","created":1,"model":"synthetic","choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}

        data: [DONE]


        """;

    [TestMethod]
    public async Task CompletedStreams_ReleaseTheirSlots()
    {
        using var http = Client(HttpStatusCode.OK, Events, "text/event-stream");
        for (var call = 0; call < 5; call++) (await StreamAsync(http)).Should().Be("Hello");
    }

    [TestMethod]
    public async Task AbandonedStreams_ReleaseTheirSlots()
    {
        using var http = Client(HttpStatusCode.OK, Events, "text/event-stream");
        for (var call = 0; call < 5; call++) (await StreamAsync(http, stopAfterFirst: true)).Should().Be("Hello");
    }

    [TestMethod]
    public async Task CompletedReplies_ReleaseTheirSlots()
    {
        using var http = Client(HttpStatusCode.OK, Reply, "application/json");
        for (var call = 0; call < 5; call++)
            (await Completion(http).GetChatMessageContentsAsync(History(), Execution()))[0].Content.Should().Be("Hello");
    }

    [TestMethod]
    public async Task FailedCalls_ReleaseTheirSlots()
    {
        using var http = Client(HttpStatusCode.NotFound, """{"error":{"message":"Synthetic","type":"invalid_request_error","code":"model_not_found"}}""", "application/json");
        for (var call = 0; call < 5; call++)
        {
            Func<Task> streaming = () => StreamAsync(http);
            (await streaming.Should().ThrowAsync<Exception>()).Which.ToString().Should().Contain("model_not_found");
            Func<Task> reply = () => Completion(http).GetChatMessageContentsAsync(History(), Execution());
            (await reply.Should().ThrowAsync<Exception>()).Which.ToString().Should().Contain("model_not_found");
        }
    }

    [TestMethod]
    public async Task OpenResponses_HoldTheirSlotsUntilDisposed()
    {
        using var http = Client(HttpStatusCode.OK, Events, "text/event-stream");
        Task<HttpResponseMessage> Open() => http.GetAsync("https://provider.example.test/", HttpCompletionOption.ResponseHeadersRead);
        using var first = await Open(); using var second = await Open();
        Func<Task> third = async () => { using var _ = await Open(); };
        await third.Should().ThrowAsync<ProviderBudgetExceededException>();
        first.Dispose();
        await third.Should().NotThrowAsync();
    }

    private static ResolvedModelSettings Settings => ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.PromptSparkChat);
    private static Microsoft.SemanticKernel.PromptExecutionSettings Execution() => OpenAIRequestSettingsBuilder.BuildSemanticKernel(Settings);
    private static IChatCompletionService Completion(HttpClient http) => ModelClientFactoryTests.Factory(http).GetChatClient(Settings);
    private static ChatHistory History() { var history = new ChatHistory(); history.AddUserMessage("Synthetic."); return history; }

    private static async Task<string> StreamAsync(HttpClient http, bool stopAfterFirst = false)
    {
        var text = new StringBuilder();
        await foreach (var update in Completion(http).GetStreamingChatMessageContentsAsync(History(), Execution()))
        {
            text.Append(update.Content);
            if (stopAfterFirst) break;
        }
        return text.ToString();
    }

    private static HttpClient Client(HttpStatusCode status, string body, string mediaType)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Llm:Enabled"] = "true", ["Llm:DailyRequestLimit"] = "1000" }).Build();
        return new HttpClient(new ProviderExecutionHandler(new ProviderExecutionBudget(configuration, TimeProvider.System))
            { InnerHandler = new Transport(status, body, mediaType) });
    }

    private sealed class Transport(HttpStatusCode status, string body, string mediaType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
    }
}

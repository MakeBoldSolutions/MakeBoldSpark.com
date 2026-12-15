using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using WebSpark.Portal.Services.OpenAI;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ModelClientFactoryTests
{
    [TestMethod]
    public async Task Factory_UsesManagedTransportAndExactModel()
    {
        using var handler = new CaptureTransport();
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
        var factory = Factory(http);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeGeneration);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        var completion = await factory.GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings));
        handler.Body.Should().Contain("gpt-6-luna");
        ((OpenAI.Chat.ChatCompletion)completion[0].InnerContent!).Model.Should().Be("synthetic-provider-model");
        http.Timeout.Should().Be(TimeSpan.FromSeconds(90));
    }

    [TestMethod]
    public async Task Sdk_IsOnlyRetryOwner_StopsAtFourAttempts()
    {
        using var handler = new FailingTransport();
        using var http = new HttpClient(handler);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        Func<Task> call = async () => await Factory(http).GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings));
        await call.Should().ThrowAsync<Exception>();
        handler.Attempts.Should().Be(4);
    }

    [TestMethod]
    public async Task CallerCancellation_StopsStalledTransportWithoutRetry()
    {
        using var handler = new FailingTransport { Stall = true };
        using var http = new HttpClient(handler);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat);
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        using var deadline = ResolvedModelSettings.CreateDeadline(caller.Token);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        Func<Task> call = async () => await Factory(http).GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: deadline.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        handler.Attempts.Should().Be(1);
    }

    internal static ModelChatClientFactory Factory(HttpClient client)
    {
        var httpFactory = new Mock<IHttpClientFactory>();
        httpFactory.Setup(x => x.CreateClient(It.IsIn(ModelProfiles.DefaultHttpClient, ModelProfiles.ConversationHttpClient))).Returns(client);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["OPENAI_API_KEY"] = "synthetic-test-key" }).Build();
        return new ModelChatClientFactory(httpFactory.Object, configuration, NullLoggerFactory.Instance);
    }

    [TestMethod]
    public async Task TotalDeadline_EndsStalledOperationAtNinetySeconds()
    {
        using var handler = new FailingTransport { Stall = true };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(90) };
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.PromptSparkChat);
        using var deadline = ResolvedModelSettings.CreateDeadline(CancellationToken.None);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Func<Task> call = async () => await Factory(http).GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: deadline.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        clock.Elapsed.TotalSeconds.Should().BeInRange(89, 100);
        handler.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task CancellationDuringBackoff_StopsBeforeSecondAttempt()
    {
        using var handler = new FailingTransport { RetryDelayMilliseconds = 60000 };
        using var http = new HttpClient(handler);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.PromptSparkChat);
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        using var deadline = ResolvedModelSettings.CreateDeadline(caller.Token);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        Func<Task> call = async () => await Factory(http).GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: deadline.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        handler.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task NonTransientUnauthorized_IsNotRetried()
    {
        using var handler = new FailingTransport { Status = HttpStatusCode.Unauthorized };
        using var http = new HttpClient(handler);
        var settings = ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.PromptSparkChat);
        var history = new ChatHistory(); history.AddUserMessage("Synthetic.");
        Func<Task> call = async () => await Factory(http).GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings));
        await call.Should().ThrowAsync<Exception>();
        handler.Attempts.Should().Be(1);
        Action invalid = () => ModelProfileResolverTests.Resolver(("OpenAI:Profiles:PromptSparkChat:Model", "unknown")).Resolve(ModelProfiles.PromptSparkChat);
        invalid.Should().Throw<ArgumentException>();
        handler.Attempts.Should().Be(1);
    }

    internal sealed class FailingTransport : HttpMessageHandler
    {
        public int Attempts { get; private set; }
        public bool Stall { get; init; }
        public HttpStatusCode Status { get; init; } = HttpStatusCode.ServiceUnavailable;
        public int RetryDelayMilliseconds { get; init; } = 1;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Attempts++;
            if (Stall) await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            var response = new HttpResponseMessage(Status)
            { Content = new StringContent("{\"error\":{\"message\":\"synthetic unavailable\"}}", Encoding.UTF8, "application/json") };
            response.Headers.Add("retry-after-ms", RetryDelayMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return response;
        }
    }
}

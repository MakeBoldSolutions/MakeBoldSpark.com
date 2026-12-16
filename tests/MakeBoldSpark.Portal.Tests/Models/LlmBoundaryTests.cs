using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using MakeBoldSpark.Api.Features.Llm;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
                services.AddAuthentication(options => { options.DefaultAuthenticateScheme = BoundaryAuth.Name; options.DefaultChallengeScheme = BoundaryAuth.Name; })
                    .AddScheme<AuthenticationSchemeOptions, BoundaryAuth>(BoundaryAuth.Name, _ => { });
            });
        });
        using var client = factory.CreateClient();
        var body = new { systemPrompt = "Synthetic", messages = new[] { new { role = "user", content = "Hello" } }, model = "caller-must-not-select-this-model" };
        using (var anonymous = await client.PostAsJsonAsync("/api/integrations/llm/v1/chat", body)) anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Add("X-Test-Scope", "different.scope");
        using (var wrong = await client.PostAsJsonAsync("/api/integrations/llm/v1/chat", body)) wrong.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        client.DefaultRequestHeaders.Remove("X-Test-Scope"); client.DefaultRequestHeaders.Add("X-Test-Scope", "openid llm.invoke");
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
        for (var call = 0; call < 10; call++) await other.Should().NotThrowAsync("a refused call must release its slot and the rest of the daily limit stays available");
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

    public sealed class BoundaryAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "MigrationBoundary";
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Scope", out var scope)) return Task.FromResult(AuthenticateResult.NoResult());
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "offline-integration"), new Claim("scope", scope.ToString())], Name));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Name)));
        }
    }
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Today = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Today;
    }
}

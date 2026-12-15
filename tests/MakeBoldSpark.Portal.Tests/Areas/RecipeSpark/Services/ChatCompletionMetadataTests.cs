using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;
using WebSpark.Portal.Areas.RecipeSpark.Services;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Services;

public partial class ChatServiceTests
{
    [TestMethod]
    public async Task FreshMetadata_UsesProviderIdentityUsageAndExactReasoningKey_PreservesHistory()
    {
        var session = await _service!.CreateSessionAsync(1);
        var old = new ChatMessageEntity { MessageId = "old", SessionId = session.SessionId, Role = "assistant", Content = "old content", Metadata = "{\"reasoning_effort\":\"historic\"}", Status = "delivered" };
        _context!.ChatMessages.Add(old); await _context.SaveChangesAsync();
        var settings = new ModelProfileResolver(new ConfigurationBuilder().Build()).Resolve(ModelProfiles.RecipeChat);
        _mockLLMService!.Setup(x => x.GetResponseAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RecipeChatCompletionResult("Fresh advice", settings, "provider-snapshot", new Usage { PromptTokens = 10, CompletionTokens = 5, TotalTokens = 15 }, "stop", 30));
        var result = await _service.SendMessageAsync(session.SessionId, session.SessionToken, "Private prompt");
        using var metadata = JsonDocument.Parse(JsonSerializer.Serialize(result.Metadata));
        metadata.RootElement.GetProperty("model").GetString().Should().Be("provider-snapshot");
        metadata.RootElement.GetProperty("requested_model").GetString().Should().Be("gpt-6-luna");
        metadata.RootElement.GetProperty("effective_reasoning_effort").GetString().Should().Be("none");
        metadata.RootElement.TryGetProperty("reasoning_effort", out _).Should().BeFalse();
        metadata.RootElement.GetProperty("token_count_source").GetString().Should().Be("Provider");
        metadata.RootElement.GetProperty("total_tokens").GetInt32().Should().Be(15);
        old.Metadata.Should().Be("{\"reasoning_effort\":\"historic\"}"); old.Content.Should().Be("old content");
    }

    [TestMethod]
    public async Task MissingProviderUsage_IsEstimated_NotInvented()
    {
        var session = await _service!.CreateSessionAsync(1);
        _mockLLMService!.Setup(x => x.GetResponseAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(), It.IsAny<CancellationToken>())).ReturnsAsync(Completion("Fresh advice"));
        var result = await _service.SendMessageAsync(session.SessionId, session.SessionToken, "Synthetic");
        using var metadata = JsonDocument.Parse(JsonSerializer.Serialize(result.Metadata));
        metadata.RootElement.GetProperty("model_source").GetString().Should().Be("RequestedFallback");
        metadata.RootElement.GetProperty("token_count_source").GetString().Should().Be("Estimated");
        metadata.RootElement.GetProperty("total_tokens").ValueKind.Should().Be(JsonValueKind.Null);
        metadata.RootElement.TryGetProperty("provider_model", out _).Should().BeFalse();
    }

    [TestMethod]
    public async Task CanceledLateCompletion_IsNeverPersistedAsSuccess()
    {
        var session = await _service!.CreateSessionAsync(1); using var caller = new CancellationTokenSource();
        _mockLLMService!.Setup(x => x.GetResponseAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(), It.IsAny<CancellationToken>()))
            .Returns(() => { caller.Cancel(); return Task.FromResult(Completion("Late success")); });
        Func<Task> call = async () => await _service.SendMessageAsync(session.SessionId, session.SessionToken, "Synthetic", caller.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        _context!.ChatMessages.Where(x => x.Role == "assistant").Should().BeEmpty();
    }

    [TestMethod]
    public async Task InvalidModelSettings_RejectBeforeUserMessageOrProviderWork()
    {
        var session = await _service!.CreateSessionAsync(1);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["OpenAI:Profiles:RecipeChat:Model"] = "unsupported-model" }).Build();
        _service = new ChatService(_context!, _mockRecipeService!.Object, _mockLLMService!.Object, configuration,
            _mockHttpContextAccessor!.Object, _mockLogger!.Object, new ModelProfileResolver(configuration));
        Func<Task> call = async () => await _service.SendMessageAsync(session.SessionId, session.SessionToken, "Synthetic");
        await call.Should().ThrowAsync<ArgumentException>();
        _context!.ChatMessages.Should().BeEmpty();
        _mockLLMService!.Verify(x => x.GetResponseAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CancellationAtSave_RestoresSessionAndDetachesAssistantSuccess()
    {
        var session = await _service!.CreateSessionAsync(1);
        using var cancellation = new CancellationTokenSource();
        using var context = new RecipeChatContext(new DbContextOptionsBuilder<RecipeChatContext>().UseSqlite(_connection!)
            .AddInterceptors(new CancelAssistantSave(cancellation)).Options);
        var configuration = new ConfigurationBuilder().Build();
        var service = new ChatService(context, _mockRecipeService!.Object, _mockLLMService!.Object, configuration,
            _mockHttpContextAccessor!.Object, _mockLogger!.Object, new ModelProfileResolver(configuration));
        _mockLLMService!.Setup(x => x.GetResponseAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(), It.IsAny<CancellationToken>())).ReturnsAsync(Completion("Never save this"));
        Func<Task> call = async () => await service.SendMessageAsync(session.SessionId, session.SessionToken, "Synthetic", cancellation.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        (await context.ChatMessages.CountAsync(x => x.Role == "assistant")).Should().Be(0);
        (await context.ChatSessions.SingleAsync()).MessageCount.Should().Be(0);
    }

    private sealed class CancelAssistantSave(CancellationTokenSource cancellation) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<ChatMessageEntity>().Any(x => x.State == EntityState.Added && x.Entity.Role == "assistant"))
                cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(result);
        }
    }

    [TestMethod]
    public async Task RecipeChat_OperationDeadlineStopsActualStalledTransportWithoutAssistantSave()
    {
        var session = await _service!.CreateSessionAsync(1);
        using var transport = new WebSpark.Portal.Tests.Models.ModelClientFactoryTests.FailingTransport { Stall = true };
        using var http = new HttpClient(transport) { Timeout = TimeSpan.FromSeconds(90) };
        var configuration = new ConfigurationBuilder().Build();
        var llm = new RecipeChatLLMService(WebSpark.Portal.Tests.Models.ModelClientFactoryTests.Factory(http), _mockRecipeService!.Object,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<RecipeChatLLMService>.Instance);
        var service = new ChatService(_context!, _mockRecipeService.Object, llm, configuration,
            _mockHttpContextAccessor!.Object, _mockLogger!.Object, new ModelProfileResolver(configuration));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Func<Task> call = async () => await service.SendMessageAsync(session.SessionId, session.SessionToken, "Synthetic");
        await call.Should().ThrowAsync<OperationCanceledException>();
        watch.Elapsed.TotalSeconds.Should().BeInRange(89, 100);
        transport.Attempts.Should().Be(1);
        (await _context!.ChatMessages.CountAsync(x => x.Role == "assistant")).Should().Be(0);
    }
}

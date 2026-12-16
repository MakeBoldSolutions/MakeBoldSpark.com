using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using WebSpark.Portal.Areas.RecipeSpark.Services;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class RecipeChatLLMServiceTests
{
    [TestMethod]
    public async Task Context_IsAsyncHistoryIsBoundedAndCompletionIsTyped()
    {
        var recipes = Recipes(); var client = new Mock<IChatCompletionService>();
        ChatHistory? captured = null;
        client.Setup(x => x.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(), It.IsAny<Kernel>(), It.IsAny<CancellationToken>()))
            .Callback<ChatHistory, PromptExecutionSettings?, Kernel?, CancellationToken>((h, _, _, _) => captured = h)
            .ReturnsAsync((IReadOnlyList<ChatMessageContent>)[new(AuthorRole.Assistant, "Synthetic advice")]);
        var factory = new Mock<IModelChatClientFactory>(); factory.Setup(x => x.GetChatClient(It.IsAny<ResolvedModelSettings>())).Returns(client.Object);
        var service = new RecipeChatLLMService(factory.Object, recipes.Object, NullLogger<RecipeChatLLMService>.Instance);
        var result = await service.GetResponseAsync(1, "Private user message", Enumerable.Range(0, 20).Select(i => ("user", "history " + i)).ToList(),
            ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat));
        result.Content.Should().Be("Synthetic advice");
        result.ProviderModel.Should().BeNull(); result.Usage.Should().BeNull();
        result.RequestedModel.Should().Be("gpt-6-luna");
        captured!.Count.Should().Be(12); captured[0].Content.Should().Contain("Synthetic recipe").And.Contain("flour");
        captured[^1].Content.Should().Be("Private user message");
        recipes.Verify(x => x.GetAsync(1, It.IsAny<CancellationToken>()), Times.Once);
        recipes.Verify(x => x.Get(It.IsAny<int>()), Times.Never);
    }

    [TestMethod]
    public async Task ActualClient_ReturnsProviderIdentityAndUsage()
    {
        using var handler = new CaptureTransport(); using var http = new HttpClient(handler);
        var service = new RecipeChatLLMService(ModelClientFactoryTests.Factory(http), Recipes().Object, NullLogger<RecipeChatLLMService>.Instance);
        var result = await service.GetResponseAsync(1, "Synthetic", [], ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat));
        result.ProviderModel.Should().Be("synthetic-provider-model"); result.Usage!.TotalTokens.Should().Be(2);
        result.EffectiveSettings.ReasoningEffort.Should().Be("none");
    }

    [TestMethod]
    public async Task ApplicationFailure_IsCalledOnce_NoOuterRetry()
    {
        var client = new Mock<IChatCompletionService>();
        client.Setup(x => x.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(), It.IsAny<Kernel>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Synthetic validation failure"));
        var factory = new Mock<IModelChatClientFactory>(); factory.Setup(x => x.GetChatClient(It.IsAny<ResolvedModelSettings>())).Returns(client.Object);
        var service = new RecipeChatLLMService(factory.Object, Recipes().Object, NullLogger<RecipeChatLLMService>.Instance);
        Func<Task> call = async () => await service.GetResponseAsync(1, "Synthetic", [], ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat));
        await call.Should().ThrowAsync<InvalidOperationException>();
        client.Verify(x => x.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(), It.IsAny<Kernel>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task LateCompletion_IsNotSuccess()
    {
        using var canceled = new CancellationTokenSource(); var client = new Mock<IChatCompletionService>();
        client.Setup(x => x.GetChatMessageContentsAsync(It.IsAny<ChatHistory>(), It.IsAny<PromptExecutionSettings>(), It.IsAny<Kernel>(), It.IsAny<CancellationToken>()))
            .Returns(() => { canceled.Cancel(); return Task.FromResult<IReadOnlyList<ChatMessageContent>>([new(AuthorRole.Assistant, "late")]); });
        var factory = new Mock<IModelChatClientFactory>(); factory.Setup(x => x.GetChatClient(It.IsAny<ResolvedModelSettings>())).Returns(client.Object);
        var service = new RecipeChatLLMService(factory.Object, Recipes().Object, NullLogger<RecipeChatLLMService>.Instance);
        Func<Task> call = async () => await service.GetResponseAsync(1, "Synthetic", [], ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat), canceled.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
    }

    private static Mock<IRecipeService> Recipes()
    {
        var recipes = new Mock<IRecipeService>();
        recipes.Setup(x => x.GetAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new RecipeModel { Id = 1, Name = "Synthetic recipe", Ingredients = "flour", Instructions = "mix" });
        return recipes;
    }

    [TestMethod]
    [DataRow("length", "partial", null)]
    [DataRow("content_filter", "partial", null)]
    [DataRow("stop", "", "refused")]
    [DataRow("stop", "", null)]
    public async Task IncompleteRefusedOrBlankProviderOutput_IsRejected(string finish, string content, string? refusal)
    {
        using var handler = new CaptureTransport { ResponseJson = System.Text.Json.JsonSerializer.Serialize(new
        {
            id = "fake", model = "provider-test", @object = "chat.completion", created = 1,
            choices = new[] { new { index = 0, finish_reason = finish, message = new { role = "assistant", content, refusal } } }
        }) };
        using var http = new HttpClient(handler);
        var service = new RecipeChatLLMService(ModelClientFactoryTests.Factory(http), Recipes().Object, NullLogger<RecipeChatLLMService>.Instance);
        Func<Task> call = async () => await service.GetResponseAsync(1, "Synthetic", [], ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat));
        await call.Should().ThrowAsync<InvalidOperationException>();
        handler.Attempts.Should().Be(1);
    }

    [TestMethod]
    [DataRow(503, 4)]
    [DataRow(401, 1)]
    public async Task ActualRecipeChat_UsesOnlySdkEligibleRetries(int status, int attempts)
    {
        using var handler = new ModelClientFactoryTests.FailingTransport { Status = (System.Net.HttpStatusCode)status };
        using var http = new HttpClient(handler);
        var service = new RecipeChatLLMService(ModelClientFactoryTests.Factory(http), Recipes().Object, NullLogger<RecipeChatLLMService>.Instance);
        Func<Task> call = async () => await service.GetResponseAsync(1, "Synthetic", [], ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat));
        await call.Should().ThrowAsync<Exception>();
        handler.Attempts.Should().Be(attempts);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ActualRecipeChat_CancellationStopsTransportOrBackoff(bool stall)
    {
        using var handler = new ModelClientFactoryTests.FailingTransport { Stall = stall, RetryDelayMilliseconds = 60000 };
        using var http = new HttpClient(handler);
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        using var deadline = ResolvedModelSettings.CreateDeadline(caller.Token);
        var service = new RecipeChatLLMService(ModelClientFactoryTests.Factory(http), Recipes().Object, NullLogger<RecipeChatLLMService>.Instance);
        Func<Task> call = async () => await service.GetResponseAsync(1, "Synthetic", [], ModelProfileResolverTests.Resolver().Resolve(ModelProfiles.RecipeChat), deadline.Token);
        await call.Should().ThrowAsync<OperationCanceledException>();
        handler.Attempts.Should().Be(1);
    }
}

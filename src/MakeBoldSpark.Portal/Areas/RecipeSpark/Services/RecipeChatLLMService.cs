using Microsoft.SemanticKernel.ChatCompletion;
using OpenAI.Chat;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using MakeBoldSpark.Recipe.Interfaces;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

public class RecipeChatLLMService(IModelChatClientFactory clients, IRecipeService recipes,
    ILogger<RecipeChatLLMService> logger) : IRecipeChatLLMService
{
    public async Task<RecipeChatCompletionResult> GetResponseAsync(int recipeId, string userMessage,
        List<(string Role, string Content)> conversationHistory, ResolvedModelSettings settings, CancellationToken cancellationToken = default)
    {
        // The caller validates once and owns the deadline through context, completion and persistence.
        cancellationToken.ThrowIfCancellationRequested();
        var recipe = await recipes.GetAsync(recipeId, cancellationToken)
            ?? throw new InvalidOperationException("Recipe context unavailable.");
        var history = new ChatHistory(BuildSystemPrompt(recipe));
        foreach (var (role, content) in conversationHistory.TakeLast(10))
        {
            if (role == "user") history.AddUserMessage(content);
            else if (role == "assistant") history.AddAssistantMessage(content);
        }
        history.AddUserMessage(userMessage);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var responses = await clients.GetChatClient(settings).GetChatMessageContentsAsync(history,
            OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var response = responses.FirstOrDefault();
        var completion = response?.InnerContent as ChatCompletion;
        if (string.IsNullOrWhiteSpace(response?.Content) || completion is { FinishReason: var reason } && reason != ChatFinishReason.Stop ||
            !string.IsNullOrEmpty(completion?.Refusal)) throw new InvalidOperationException("Completion is incomplete or refused.");
        try { logger.LogInformation("Recipe completion requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs}",
            settings.RequestedModel, completion?.Model, settings.ReasoningEffort, watch.ElapsedMilliseconds); } catch { }
        return new RecipeChatCompletionResult(response.Content, settings, completion?.Model,
            completion?.Usage == null ? null : new Usage { PromptTokens = completion.Usage.InputTokenCount,
                CompletionTokens = completion.Usage.OutputTokenCount, TotalTokens = completion.Usage.TotalTokenCount },
            completion?.FinishReason.ToString(), watch.ElapsedMilliseconds);
    }
    private string BuildSystemPrompt(dynamic recipe)
    {
        var ingredients = recipe.Ingredients is string ingredientsStr 
            ? ingredientsStr 
            : string.Join(", ", recipe.Ingredients ?? new string[] { });

        var instructions = recipe.Instructions is string instructionsStr 
            ? instructionsStr 
            : string.Join(" ", recipe.Instructions ?? new string[] { });

        return $@"You are MoM, a friendly cooking assistant helping with recipes. 
You provide helpful, concise answers about cooking techniques, ingredients, and recipe modifications.

Current Recipe: {recipe.Name}
Ingredients: {ingredients}
Instructions: {instructions}

Guidelines:
- Keep responses under 200 tokens (2-4 sentences)
- Be friendly and encouraging
- Provide specific, actionable advice
- Only respond in English
- If asked about something not related to this recipe or cooking, politely redirect to the recipe topic
- For ingredient substitutions, explain the impact on taste/texture
- For timing questions, be specific with time ranges
- For technique questions, provide step-by-step guidance when needed";
    }

}

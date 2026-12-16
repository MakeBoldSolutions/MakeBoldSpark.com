namespace WebSpark.Portal.Areas.RecipeSpark.Services;

/// <summary>
/// Service interface for LLM integration
/// </summary>
public interface IRecipeChatLLMService
{
    /// <summary>
    /// Gets an LLM response for a user message about a recipe
    /// </summary>
    /// <param name="recipeId">The recipe ID for context</param>
    /// <param name="userMessage">The user's message</param>
    /// <param name="conversationHistory">Previous messages in the conversation</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The LLM-generated response</returns>
    Task<RecipeChatCompletionResult> GetResponseAsync(int recipeId, string userMessage, List<(string Role, string Content)> conversationHistory,
        global::PromptSpark.Domain.Models.OpenAI.ResolvedModelSettings settings, CancellationToken cancellationToken = default);
}

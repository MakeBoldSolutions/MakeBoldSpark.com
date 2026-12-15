using WebSpark.Portal.Areas.RecipeSpark.Models;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

/// <summary>
/// Service interface for Recipe Chat operations
/// </summary>
public interface IChatService
{
    /// <summary>
    /// Creates a new chat session for a recipe
    /// </summary>
    /// <param name="recipeId">The ID of the recipe</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The created chat session</returns>
    Task<ChatSessionModel> CreateSessionAsync(int recipeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a message in a chat session and receives LLM response
    /// </summary>
    /// <param name="sessionId">The session ID</param>
    /// <param name="sessionToken">The session token for ownership validation</param>
    /// <param name="message">The user's message</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The assistant's response message</returns>
    Task<ChatMessageModel> SendMessageAsync(string sessionId, string sessionToken, string message, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a chat session with message history
    /// </summary>
    /// <param name="sessionId">The session ID</param>
    /// <param name="sessionToken">The session token for ownership validation</param>
    /// <param name="pageNumber">Page number for message pagination</param>
    /// <param name="pageSize">Page size for message pagination</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The chat session with messages</returns>
    Task<ChatSessionModel?> GetSessionAsync(string sessionId, string sessionToken, int pageNumber = 1, int pageSize = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a chat session (soft delete)
    /// </summary>
    /// <param name="sessionId">The session ID</param>
    /// <param name="sessionToken">The session token for ownership validation</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if deleted successfully</returns>
    Task<bool> DeleteSessionAsync(string sessionId, string sessionToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Rates a message
    /// </summary>
    /// <param name="sessionId">The session ID</param>
    /// <param name="messageId">The message ID</param>
    /// <param name="sessionToken">The session token for ownership validation</param>
    /// <param name="rating">The rating (1 or -1)</param>
    /// <param name="feedbackText">Optional feedback text</param>
    /// <param name="ipAddress">Client IP address</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>The created rating</returns>
    Task<MessageRatingModel> RateMessageAsync(string sessionId, string messageId, string sessionToken, int rating, string? feedbackText, string ipAddress, CancellationToken cancellationToken = default);
}

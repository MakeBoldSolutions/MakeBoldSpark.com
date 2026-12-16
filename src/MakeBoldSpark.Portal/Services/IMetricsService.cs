namespace WebSpark.Portal.Services;

/// <summary>
/// Interface for Application Insights metrics tracking
/// Tracks: sessions created, messages sent, LLM latency, error rates
/// </summary>
public interface IMetricsService
{
    /// <summary>
    /// Track when a chat session is created
    /// </summary>
    /// <param name="recipeId">Recipe ID</param>
    /// <param name="apiKeyId">API Key ID</param>
    void TrackSessionCreated(int recipeId, string apiKeyId);

    /// <summary>
    /// Track when a  message is sent
    /// </summary>
    /// <param name="sessionId">Session ID</param>
    /// <param name="recipeId">Recipe ID</param>
    /// <param name="apiKeyId">API Key ID</param>
    void TrackMessageSent(string sessionId, int recipeId, string apiKeyId);

    /// <summary>
    /// Track LLM response latency
    /// </summary>
    /// <param name="sessionId">Session ID</param>
    /// <param name="recipeId">Recipe ID</param>
    /// <param name="latencyMs">Latency in milliseconds</param>
    /// <param name="model">LLM model used</param>
    /// <param name="tokenCount">Token count (optional)</param>
    void TrackLLMLatency(string sessionId, int recipeId, long latencyMs, string model, int? tokenCount = null);

    /// <summary>
    /// Track API errors
    /// </summary>
    /// <param name="endpoint">API endpoint</param>
    /// <param name="statusCode">HTTP status code</param>
    /// <param name="errorMessage">Error message</param>
    /// <param name="sessionId">Session ID (optional)</param>
    void TrackError(string endpoint, int statusCode, string errorMessage, string? sessionId = null);

    /// <summary>
    /// Track hint requests
    /// </summary>
    /// <param name="recipeId">Recipe ID</param>
    /// <param name="hintCount">Number of hints returned</param>
    void TrackHintsRetrieved(int recipeId, int hintCount);

    /// <summary>
    /// Track message ratings
    /// </summary>
    /// <param name="messageId">Message ID</param>
    /// <param name="sessionId">Session ID</param>
    /// <param name="rating">Rating value (1 or -1)</param>
    void TrackMessageRating(string messageId, string sessionId, int rating);

    /// <summary>
    /// Track session deletions
    /// </summary>
    /// <param name="sessionId">Session ID</param>
    /// <param name="messageCount">Number of messages in session</param>
    void TrackSessionDeleted(string sessionId, int messageCount);
}

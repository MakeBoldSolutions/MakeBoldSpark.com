namespace WebSpark.Portal.Services;

/// <summary>
/// No-op implementation of IMetricsService for development without Application Insights
/// All methods are empty - metrics are not tracked
/// </summary>
public class NoOpMetricsService : IMetricsService
{
    public void TrackSessionCreated(int recipeId, string apiKeyId)
    {
        // No-op
    }

    public void TrackMessageSent(string sessionId, int recipeId, string apiKeyId)
    {
        // No-op
    }

    public void TrackLLMLatency(string sessionId, int recipeId, long latencyMs, string model, int? tokenCount = null)
    {
        // No-op
    }

    public void TrackError(string endpoint, int statusCode, string errorMessage, string? sessionId = null)
    {
        // No-op
    }

    public void TrackHintsRetrieved(int recipeId, int hintCount)
    {
        // No-op
    }

    public void TrackMessageRating(string messageId, string sessionId, int rating)
    {
        // No-op
    }

    public void TrackSessionDeleted(string sessionId, int messageCount)
    {
        // No-op
    }
}

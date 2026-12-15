using Microsoft.ApplicationInsights;
using Microsoft.ApplicationInsights.DataContracts;

namespace WebSpark.Portal.Services;

/// <summary>
/// Application Insights implementation for metrics tracking
/// Tracks sessions, messages, LLM performance, and error rates
/// </summary>
public class MetricsService : IMetricsService
{
    private readonly TelemetryClient _telemetryClient;
    private readonly ILogger<MetricsService> _logger;

    public MetricsService(TelemetryClient telemetryClient, ILogger<MetricsService> logger)
    {
        _telemetryClient = telemetryClient;
        _logger = logger;
    }

    public void TrackSessionCreated(int recipeId, string apiKeyId)
    {
        try
        {
            _telemetryClient.TrackEvent("RecipeChat.SessionCreated", new Dictionary<string, string>
            {
                ["RecipeId"] = recipeId.ToString(),
                ["ApiKeyId"] = apiKeyId
            });

            _telemetryClient.GetMetric("RecipeChat.Sessions.Created").TrackValue(1);

            _logger.LogDebug("Tracked session created metric: RecipeId={RecipeId}, ApiKeyId={ApiKeyId}",
                recipeId, apiKeyId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track session created metric");
        }
    }

    public void TrackMessageSent(string sessionId, int recipeId, string apiKeyId)
    {
        try
        {
            _telemetryClient.TrackEvent("RecipeChat.MessageSent", new Dictionary<string, string>
            {
                ["SessionId"] = sessionId,
                ["RecipeId"] = recipeId.ToString(),
                ["ApiKeyId"] = apiKeyId
            });

            _telemetryClient.GetMetric("RecipeChat.Messages.Sent").TrackValue(1);

            _logger.LogDebug("Tracked message sent metric: SessionId={SessionId}, RecipeId={RecipeId}",
                sessionId, recipeId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track message sent metric");
        }
    }

    public void TrackLLMLatency(string sessionId, int recipeId, long latencyMs, string model, int? tokenCount = null)
    {
        try
        {
            var properties = new Dictionary<string, string>
            {
                ["SessionId"] = sessionId,
                ["RecipeId"] = recipeId.ToString(),
                ["Model"] = model
            };

            if (tokenCount.HasValue)
            {
                properties["TokenCount"] = tokenCount.Value.ToString();
            }

            _telemetryClient.TrackEvent("RecipeChat.LLM.Response", properties);

            var dependency = new DependencyTelemetry
            {
                Name = "OpenAI LLM Call",
                Type = "HTTP",
                Data = $"Model: {model}",
                Duration = TimeSpan.FromMilliseconds(latencyMs),
                Success = true,
                Timestamp = DateTimeOffset.UtcNow
            };
            _telemetryClient.TrackDependency(dependency);

            _telemetryClient.GetMetric("RecipeChat.LLM.LatencyMs").TrackValue(latencyMs);
            if (tokenCount.HasValue)
            {
                _telemetryClient.GetMetric("RecipeChat.LLM.TokenCount").TrackValue(tokenCount.Value);
            }

            _logger.LogDebug("Tracked LLM latency metric: SessionId={SessionId}, LatencyMs={LatencyMs}, Model={Model}",
                sessionId, latencyMs, model);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track LLM latency metric");
        }
    }

    public void TrackError(string endpoint, int statusCode, string errorMessage, string? sessionId = null)
    {
        try
        {
            var properties = new Dictionary<string, string>
            {
                ["Endpoint"] = endpoint,
                ["StatusCode"] = statusCode.ToString(),
                ["ErrorMessage"] = errorMessage
            };

            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                properties["SessionId"] = sessionId;
            }

            _telemetryClient.TrackEvent("RecipeChat.Error", properties);

            _telemetryClient.GetMetric("RecipeChat.Errors.Count").TrackValue(1);

            _logger.LogDebug("Tracked error metric: Endpoint={Endpoint}, StatusCode={StatusCode}",
                endpoint, statusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track error metric");
        }
    }

    public void TrackHintsRetrieved(int recipeId, int hintCount)
    {
        try
        {
            _telemetryClient.TrackEvent("RecipeChat.HintsRetrieved", new Dictionary<string, string>
            {
                ["RecipeId"] = recipeId.ToString()
            });

            _telemetryClient.GetMetric("RecipeChat.Hints.Retrieved").TrackValue(1);
            _telemetryClient.GetMetric("RecipeChat.Hints.Count").TrackValue(hintCount);

            _logger.LogDebug("Tracked hints retrieved metric: RecipeId={RecipeId}, HintCount={HintCount}",
                recipeId, hintCount);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track hints retrieved metric");
        }
    }

    public void TrackMessageRating(string messageId, string sessionId, int rating)
    {
        try
        {
            _telemetryClient.TrackEvent("RecipeChat.MessageRated", new Dictionary<string, string>
            {
                ["MessageId"] = messageId,
                ["SessionId"] = sessionId,
                ["Rating"] = rating.ToString()
            });

            if (rating > 0)
            {
                _telemetryClient.GetMetric("RecipeChat.Ratings.Positive").TrackValue(1);
            }
            else
            {
                _telemetryClient.GetMetric("RecipeChat.Ratings.Negative").TrackValue(1);
            }

            _logger.LogDebug("Tracked message rating metric: MessageId={MessageId}, Rating={Rating}",
                messageId, rating);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track message rating metric");
        }
    }

    public void TrackSessionDeleted(string sessionId, int messageCount)
    {
        try
        {
            _telemetryClient.TrackEvent("RecipeChat.SessionDeleted", new Dictionary<string, string>
            {
                ["SessionId"] = sessionId
            });

            _telemetryClient.GetMetric("RecipeChat.Sessions.Deleted").TrackValue(1);
            _telemetryClient.GetMetric("RecipeChat.Sessions.MessageCount").TrackValue(messageCount);

            _logger.LogDebug("Tracked session deleted metric: SessionId={SessionId}, MessageCount={MessageCount}",
                sessionId, messageCount);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to track session deleted metric");
        }
    }
}

namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// SEO audit logger that sends warnings to Application Insights (when available)
/// All operations are non-blocking/fire-and-forget per Constitution Principle 4
/// </summary>
public class SeoAuditLogger : ISeoAuditLogger
{
    private readonly ILogger<SeoAuditLogger> _logger;

    public SeoAuditLogger(ILogger<SeoAuditLogger> logger)
    {
        _logger = logger;
    }

    public void LogMissingMetadata(string path, string reason)
    {
        var properties = new Dictionary<string, string>
        {
            ["EventType"] = "MissingMetadata",
            ["Path"] = path,
            ["Reason"] = reason,
            ["Severity"] = "Warning"
        };

        LogEvent("SEO_MissingMetadata", properties);
    }

    public void LogBlockedUrl(string path, string blockReason)
    {
        var properties = new Dictionary<string, string>
        {
            ["EventType"] = "BlockedUrl",
            ["Path"] = path,
            ["BlockReason"] = blockReason,
            ["Severity"] = "Info"
        };

        LogEvent("SEO_BlockedUrl", properties);
    }

    public void LogCanonicalMismatch(string requestedUrl, string canonicalUrl)
    {
        var properties = new Dictionary<string, string>
        {
            ["EventType"] = "CanonicalMismatch",
            ["RequestedUrl"] = requestedUrl,
            ["CanonicalUrl"] = canonicalUrl,
            ["Severity"] = "Warning"
        };

        LogEvent("SEO_CanonicalMismatch", properties);
    }

    public void Log404Spike(int notFoundCount, TimeSpan duration)
    {
        var properties = new Dictionary<string, string>
        {
            ["EventType"] = "404Spike",
            ["NotFoundCount"] = notFoundCount.ToString(),
            ["DurationMinutes"] = duration.TotalMinutes.ToString("F2"),
            ["Severity"] = "Error"
        };

        var metrics = new Dictionary<string, double>
        {
            ["NotFoundCount"] = notFoundCount,
            ["DurationMinutes"] = duration.TotalMinutes
        };

        LogEvent("SEO_404Spike", properties, metrics);
    }

    public void LogMissingStructuredData(string path, string schemaType)
    {
        var properties = new Dictionary<string, string>
        {
            ["EventType"] = "MissingStructuredData",
            ["Path"] = path,
            ["SchemaType"] = schemaType,
            ["Severity"] = "Warning"
        };

        LogEvent("SEO_MissingStructuredData", properties);
    }

    public void LogBrokenSitemapImage(string pageUrl, string imageUrl)
    {
        var properties = new Dictionary<string, string>
        {
            ["EventType"] = "BrokenSitemapImage",
            ["PageUrl"] = pageUrl,
            ["ImageUrl"] = imageUrl,
            ["Severity"] = "Warning"
        };

        LogEvent("SEO_BrokenSitemapImage", properties);
    }

    private void LogEvent(string eventName, Dictionary<string, string> properties, Dictionary<string, double>? metrics = null)
    {
        try
        {
            // Fire-and-forget: don't await or block on telemetry
            Task.Run(() =>
            {
                try
                {
                    // Log structured event to standard logging
                    // In production with Application Insights configured, these will be captured automatically
                    var severity = properties.GetValueOrDefault("Severity", "Info");
                    var message = $"SEO Audit: {eventName} - {string.Join(", ", properties.Select(p => $"{p.Key}={p.Value}"))}";
                    
                    if (metrics != null && metrics.Any())
                    {
                        message += $" [Metrics: {string.Join(", ", metrics.Select(m => $"{m.Key}={m.Value}"))}]";
                    }
                    
                    switch (severity)
                    {
                        case "Error":
                            _logger.LogError(message);
                            break;
                        case "Warning":
                            _logger.LogWarning(message);
                            break;
                        default:
                            _logger.LogInformation(message);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    // Never throw from telemetry - just log locally
                    _logger.LogError(ex, "Failed to send SEO audit telemetry for {EventName}", eventName);
                }
            });
        }
        catch (Exception ex)
        {
            // Defensive: even Task.Run shouldn't throw, but catch anyway
            _logger.LogError(ex, "Failed to queue SEO audit telemetry for {EventName}", eventName);
        }
    }
}

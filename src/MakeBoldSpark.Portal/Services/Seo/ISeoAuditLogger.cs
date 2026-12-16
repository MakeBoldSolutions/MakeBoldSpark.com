namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Service for logging SEO-related warnings and audit events to Application Insights
/// </summary>
public interface ISeoAuditLogger
{
    /// <summary>
    /// Log a missing metadata event (e.g., no navigation.json match)
    /// </summary>
    void LogMissingMetadata(string path, string reason);

    /// <summary>
    /// Log a blocked URL event (e.g., robots.txt disallow, noindex)
    /// </summary>
    void LogBlockedUrl(string path, string blockReason);

    /// <summary>
    /// Log a canonical URL mismatch (e.g., requested URL differs from canonical)
    /// </summary>
    void LogCanonicalMismatch(string requestedUrl, string canonicalUrl);

    /// <summary>
    /// Log a 404 spike event (when 404 rate exceeds threshold)
    /// </summary>
    void Log404Spike(int notFoundCount, TimeSpan duration);

    /// <summary>
    /// Log missing structured data (e.g., Article schema missing on blog post)
    /// </summary>
    void LogMissingStructuredData(string path, string schemaType);

    /// <summary>
    /// Log a broken image reference in sitemap
    /// </summary>
    void LogBrokenSitemapImage(string pageUrl, string imageUrl);
}

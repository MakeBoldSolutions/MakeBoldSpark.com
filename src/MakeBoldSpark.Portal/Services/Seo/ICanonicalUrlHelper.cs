namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Service for generating and normalizing canonical URLs
/// </summary>
public interface ICanonicalUrlHelper
{
    /// <summary>
    /// Generate canonical URL for current request
    /// </summary>
    string GetCanonicalUrl(HttpContext context);

    /// <summary>
    /// Generate canonical URL for specific path and query parameters
    /// </summary>
    string GetCanonicalUrl(string path, IDictionary<string, string>? queryParams = null);

    /// <summary>
    /// Normalize URL (lowercase, no trailing slash, strip forbidden params)
    /// </summary>
    string NormalizeUrl(string url);

    /// <summary>
    /// Get allowed query parameters for a specific route
    /// </summary>
    IEnumerable<string> GetAllowedParams(string path);
}

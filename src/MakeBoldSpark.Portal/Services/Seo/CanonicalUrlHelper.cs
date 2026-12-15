using Microsoft.Extensions.Options;
using System.Text;
using System.Web;

namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Implementation of canonical URL generation with per-route parameter allowlists
/// </summary>
public class CanonicalUrlHelper : ICanonicalUrlHelper
{
    private readonly SeoOptions _options;
    private readonly INavigationMetadataService _metadataService;
    private readonly ILogger<CanonicalUrlHelper> _logger;

    public CanonicalUrlHelper(
        IOptions<SeoOptions> options,
        INavigationMetadataService metadataService,
        ILogger<CanonicalUrlHelper> logger)
    {
        _options = options.Value;
        _metadataService = metadataService;
        _logger = logger;
    }

    public string GetCanonicalUrl(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "/";
        var queryParams = context.Request.Query.ToDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.ToString()
        );
        return GetCanonicalUrl(path, queryParams);
    }

    public string GetCanonicalUrl(string path, IDictionary<string, string>? queryParams = null)
    {
        // Normalize path
        path = NormalizePath(path);

        // Get allowed parameters for this route
        var allowedParams = GetAllowedParams(path).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Build query string with only allowed parameters
        var sb = new StringBuilder();
        if (queryParams != null && allowedParams.Count > 0)
        {
            var filteredParams = queryParams
                .Where(kvp => allowedParams.Contains(kvp.Key) && 
                             !_options.ForbiddenCanonicalParams.Contains(kvp.Key, StringComparer.OrdinalIgnoreCase))
                .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (filteredParams.Any())
            {
                sb.Append('?');
                sb.Append(string.Join("&", filteredParams.Select(kvp => 
                    $"{HttpUtility.UrlEncode(kvp.Key)}={HttpUtility.UrlEncode(kvp.Value)}")));
            }
        }

        // Combine base URL, path, and query string
        var canonicalUrl = $"{_options.BaseUrl.TrimEnd('/')}{path}{sb}";
        return canonicalUrl;
    }

    public string NormalizeUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "/";

        try
        {
            var uri = new Uri(url, UriKind.RelativeOrAbsolute);
            
            if (uri.IsAbsoluteUri)
            {
                // Extract path from absolute URL
                url = uri.PathAndQuery;
            }

            // Parse path and query
            var parts = url.Split('?', 2);
            var path = NormalizePath(parts[0]);

            // If there's a query string, filter it
            if (parts.Length > 1)
            {
                var queryParams = HttpUtility.ParseQueryString(parts[1]);
                var allowed = GetAllowedParams(path).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var filtered = queryParams.AllKeys
                    .Where(k => k != null && allowed.Contains(k) && 
                               !_options.ForbiddenCanonicalParams.Contains(k, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                    .Select(k => $"{k}={queryParams[k]}")
                    .ToList();

                if (filtered.Any())
                {
                    path += "?" + string.Join("&", filtered);
                }
            }

            return path;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to normalize URL: {Url}", url);
            return "/";
        }
    }

    public IEnumerable<string> GetAllowedParams(string path)
    {
        // Normalize path for matching
        path = NormalizePath(path);
        
        // Try to find matching menu item from navigation metadata
        var (_, _, _, _) = _metadataService.TryMatch(path);
        
        // Since TryMatch doesn't return allowedCanonicalParams yet, we need to get it directly
        // For common routes, define default allowed parameters
        var commonAllowedParams = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            { "/promptspark/chatcompletion", new List<string> { "conversationId", "variant" } },
            { "/promptspark", new List<string> { "conversationId" } },
            { "/recipespark/recipe", new List<string> { "page", "category", "search" } },
            { "/recipespark", new List<string> { "category", "search" } },
            { "/triviaspark/jshow", new List<string> { "gameId" } },
            { "/triviaspark", new List<string> { "gameId" } },
            { "/webcms/blog", new List<string> { "page" } },
            { "/webcms", new List<string> { "page" } },
            { "/asyncspark/artinstitute", new List<string> { "page", "search" } },
            { "/githubspark/repository", new List<string> { "owner", "repo" } }
        };
        
        // Try exact match first
        if (commonAllowedParams.TryGetValue(path, out var allowedParams))
        {
            _logger.LogDebug("Found allowed params for path {Path}: {Params}", path, string.Join(", ", allowedParams));
            return allowedParams;
        }
        
        // Try prefix match for child routes
        var matchingKey = commonAllowedParams.Keys
            .Where(k => path.StartsWith(k, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(k => k.Length)
            .FirstOrDefault();
            
        if (matchingKey != null)
        {
            _logger.LogDebug("Found prefix match for path {Path} with key {Key}", path, matchingKey);
            return commonAllowedParams[matchingKey];
        }
        
        return Enumerable.Empty<string>();
    }

    private string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "/";

        // Trim whitespace
        path = path.Trim();

        // Ensure starts with /
        if (!path.StartsWith('/'))
            path = "/" + path;

        // Remove trailing slash (except for root)
        if (_options.RemoveTrailingSlash && path.Length > 1 && path.EndsWith('/'))
            path = path.TrimEnd('/');

        // Lowercase if configured
        if (_options.EnforceLowercaseUrls)
            path = path.ToLowerInvariant();

        return path;
    }
}

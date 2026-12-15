using Microsoft.Extensions.Options;

namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Service for generating pagination metadata (rel=prev/next link tags)
/// </summary>
public class PaginationMetadataService : IPaginationMetadataService
{
    private readonly SeoOptions _seoOptions;
    private readonly ILogger<PaginationMetadataService> _logger;

    public PaginationMetadataService(
        IOptions<SeoOptions> seoOptions,
        ILogger<PaginationMetadataService> logger)
    {
        _seoOptions = seoOptions?.Value ?? throw new ArgumentNullException(nameof(seoOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public (string? prevUrl, string? nextUrl) GetPaginationUrls(
        string basePath, 
        int currentPage, 
        int totalPages, 
        Dictionary<string, string>? queryParams = null)
    {
        if (string.IsNullOrWhiteSpace(basePath))
        {
            throw new ArgumentException("Base path cannot be null or empty", nameof(basePath));
        }

        if (currentPage < 1)
        {
            _logger.LogWarning("Invalid current page {CurrentPage}, defaulting to 1", currentPage);
            currentPage = 1;
        }

        if (totalPages < 1)
        {
            _logger.LogWarning("Invalid total pages {TotalPages}, returning no pagination", totalPages);
            return (null, null);
        }

        string? prevUrl = null;
        string? nextUrl = null;

        // Normalize base path
        basePath = NormalizePath(basePath);

        // Build query string from params (excluding 'page')
        var queryString = BuildQueryString(queryParams);

        // Previous page URL
        if (currentPage > 1)
        {
            var prevPage = currentPage - 1;
            prevUrl = prevPage == 1 
                ? $"{basePath}{queryString}" // First page doesn't need ?page=1
                : $"{basePath}{CombineQueryString(queryString, $"page={prevPage}")}";
        }

        // Next page URL
        if (currentPage < totalPages)
        {
            var nextPage = currentPage + 1;
            nextUrl = $"{basePath}{CombineQueryString(queryString, $"page={nextPage}")}";
        }

        _logger.LogDebug(
            "Generated pagination URLs for {BasePath}, page {CurrentPage}/{TotalPages}: prev={PrevUrl}, next={NextUrl}",
            basePath, currentPage, totalPages, prevUrl, nextUrl);

        return (prevUrl, nextUrl);
    }

    private string NormalizePath(string path)
    {
        // Remove trailing slash if present (unless it's root "/")
        if (_seoOptions.RemoveTrailingSlash && path.Length > 1 && path.EndsWith('/'))
        {
            path = path.TrimEnd('/');
        }

        // Enforce lowercase
        if (_seoOptions.EnforceLowercaseUrls)
        {
            path = path.ToLowerInvariant();
        }

        return path;
    }

    private string BuildQueryString(Dictionary<string, string>? queryParams)
    {
        if (queryParams == null || !queryParams.Any())
        {
            return string.Empty;
        }

        // Sort parameters for canonical consistency
        var sortedParams = queryParams
            .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kvp => $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}");

        return "?" + string.Join("&", sortedParams);
    }

    private string CombineQueryString(string existingQuery, string newParam)
    {
        if (string.IsNullOrEmpty(existingQuery))
        {
            return "?" + newParam;
        }

        return existingQuery + "&" + newParam;
    }
}

namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Service for generating pagination metadata (rel=prev/next link tags)
/// </summary>
public interface IPaginationMetadataService
{
    /// <summary>
    /// Generates pagination link tags for current page
    /// </summary>
    /// <param name="basePath">Base path without query string (e.g., "/webcms/blog")</param>
    /// <param name="currentPage">Current page number (1-based)</param>
    /// <param name="totalPages">Total number of pages</param>
    /// <param name="queryParams">Additional query parameters to preserve (e.g., category, search)</param>
    /// <returns>Tuple with (prevUrl, nextUrl) - null if no previous/next page exists</returns>
    (string? prevUrl, string? nextUrl) GetPaginationUrls(string basePath, int currentPage, int totalPages, Dictionary<string, string>? queryParams = null);
}

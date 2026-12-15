namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// Standard API response wrapper for successful responses
/// </summary>
/// <typeparam name="T">The type of data being returned</typeparam>
public class ApiResponse<T>
{
    /// <summary>
    /// The response data
    /// </summary>
    public T? Data { get; set; }

    /// <summary>
    /// Whether the operation was successful
    /// </summary>
    public bool Success { get; set; } = true;

    /// <summary>
    /// Optional message describing the result
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// Optional pagination metadata for list responses
    /// </summary>
    public PaginationMetadata? Pagination { get; set; }
}

/// <summary>
/// Pagination metadata for paginated list responses
/// </summary>
public class PaginationMetadata
{
    /// <summary>
    /// Current page number (1-based)
    /// </summary>
    public int PageNumber { get; set; }

    /// <summary>
    /// Number of items per page
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Total number of pages
    /// </summary>
    public int TotalPages { get; set; }

    /// <summary>
    /// Total number of records across all pages
    /// </summary>
    public int TotalRecords { get; set; }

    /// <summary>
    /// Whether there is a next page
    /// </summary>
    public bool HasNext => PageNumber < TotalPages;

    /// <summary>
    /// Whether there is a previous page
    /// </summary>
    public bool HasPrevious => PageNumber > 1;
}

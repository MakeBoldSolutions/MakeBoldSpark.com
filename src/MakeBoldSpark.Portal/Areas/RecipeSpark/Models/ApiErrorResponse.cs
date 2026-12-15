namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// Standard API response wrapper for error responses
/// </summary>
public class ApiErrorResponse
{
    /// <summary>
    /// Always false for error responses
    /// </summary>
    public bool Success { get; set; } = false;

    /// <summary>
    /// Error message describing what went wrong
    /// </summary>
    public string Message { get; set; } = null!;

    /// <summary>
    /// Optional detailed error information (e.g., stack trace in development)
    /// </summary>
    public string? Details { get; set; }

    /// <summary>
    /// Field-specific validation errors
    /// </summary>
    public Dictionary<string, List<string>>? ValidationErrors { get; set; }
}

namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// Configuration for API Key authentication
/// Supports both plaintext (development) and SHA256-hashed (production) keys
/// </summary>
public class ApiKeyConfiguration
{
    /// <summary>
    /// Unique identifier for this API key
    /// </summary>
    public string KeyId { get; set; } = null!;

    /// <summary>
    /// API key value (plaintext in dev, SHA256 hash in prod)
    /// </summary>
    public string ApiKey { get; set; } = null!;

    /// <summary>
    /// SHA256 hash of the API key (optional, for hashed keys)
    /// </summary>
    public string? HashedKey { get; set; }

    /// <summary>
    /// Organization or application this key was issued to
    /// </summary>
    public string IssuedTo { get; set; } = null!;

    /// <summary>
    /// When this key was created
    /// </summary>
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this key expires (null = never expires)
    /// </summary>
    public DateTime? ExpiresDate { get; set; }

    /// <summary>
    /// Whether this key is currently active
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Last time this key was used (updated on each request)
    /// </summary>
    public DateTime? LastUsedDate { get; set; }

    /// <summary>
    /// Total number of requests made with this key
    /// </summary>
    public int RequestCount { get; set; } = 0;

    /// <summary>
    /// Whether the ApiKey property contains a hash (true) or plaintext (false)
    /// </summary>
    public bool IsHashed { get; set; } = false;
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebSpark.Portal.Areas.RecipeSpark.Data.Entities;

/// <summary>
/// Represents the a conversation about a specific recipe.
/// </summary>
public class ChatSessionEntity
{
    /// <summary>
    /// Primary key - Cryptographically secure random 32-char hex (128 bits)
    /// Generated via: Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()
    /// </summary>
    [Key]
    [MaxLength(32)]
    public string SessionId { get; set; } = null!;

    /// <summary>
    /// Ownership token - Cryptographically secure random 32-char hex (separate from SessionId)
    /// Client must provide this for all session operations
    /// Generated via: Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()
    /// </summary>
    [Required]
    [MaxLength(32)]
    public string SessionToken { get; set; } = null!;

    /// <summary>
    /// Foreign key to recipe (from RecipeModel via IRecipeService)
    /// </summary>
    [Required]
    public int RecipeId { get; set; }

    /// <summary>
    /// Denormalized recipe name for quick display (avoid join on every query)
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string RecipeName { get; set; } = null!;

    /// <summary>
    /// Session status: "active", "expired", "deleted"
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "active";

    /// <summary>
    /// UTC timestamp of session creation
    /// </summary>
    [Required]
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// UTC timestamp of last message (for activity tracking)
    /// </summary>
    [Required]
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// UTC timestamp when session becomes inaccessible (2 hours from creation)
    /// </summary>
    [Required]
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Count of messages in session (for pagination, limits)
    /// </summary>
    public int MessageCount { get; set; } = 0;

    /// <summary>
    /// IP address of client (for rate limiting analytics)
    /// Stores X-Forwarded-For if available (Azure App Service)
    /// </summary>
    [MaxLength(45)] // IPv6 max length
    public string? IpAddress { get; set; }

    /// <summary>
    /// JSON snapshot of recipe at session creation (for versioning)
    /// Prevents chat breaking if recipe is edited mid-session
    /// </summary>
    [Column(TypeName = "TEXT")]
    public string? RecipeSnapshot { get; set; }

    /// <summary>
    /// Navigation property to messages (cascade delete)
    /// </summary>
    public List<ChatMessageEntity> Messages { get; set; } = new();
}

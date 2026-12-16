namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// DTO for chat session data
/// </summary>
public class ChatSessionModel
{
    /// <summary>
    /// Primary key - cryptographically secure random 32-char hex
    /// </summary>
    public string SessionId { get; set; } = null!;

    /// <summary>
    /// Ownership token - client must store and provide for all operations
    /// </summary>
    public string SessionToken { get; set; } = null!;

    /// <summary>
    /// Foreign key to recipe
    /// </summary>
    public int RecipeId { get; set; }

    /// <summary>
    /// Recipe name (denormalized for quick display)
    /// </summary>
    public string RecipeName { get; set; } = null!;

    /// <summary>
    /// Session status: "active", "expired", "deleted"
    /// </summary>
    public string Status { get; set; } = null!;

    /// <summary>
    /// UTC timestamp of session creation
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// UTC timestamp of last message
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// UTC timestamp when session expires
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Count of messages in session
    /// </summary>
    public int MessageCount { get; set; }

    /// <summary>
    /// Messages in the session (optional, for GET requests)
    /// </summary>
    public List<ChatMessageModel>? Messages { get; set; }
}

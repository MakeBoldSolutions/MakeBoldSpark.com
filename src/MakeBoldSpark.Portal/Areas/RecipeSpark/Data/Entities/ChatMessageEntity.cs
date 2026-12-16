using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebSpark.Portal.Areas.RecipeSpark.Data.Entities;

/// <summary>
/// Individual messages within a conversation (user queries + LLM responses).
/// </summary>
public class ChatMessageEntity
{
    /// <summary>
    /// Primary key - Cryptographically secure random 32-char hex (128 bits)
    /// Generated via: Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()
    /// </summary>
    [Key]
    [MaxLength(32)]
    public string MessageId { get; set; } = null!;

    /// <summary>
    /// Foreign key to session (cascade delete when session deleted)
    /// </summary>
    [Required]
    [MaxLength(32)]
    public string SessionId { get; set; } = null!;

    /// <summary>
    /// Message role: "user" or "assistant"
    /// System messages not stored (generated dynamically in RecipeChatLLMService)
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Role { get; set; } = null!;

    /// <summary>
    /// Message content (plain text)
    /// User: max 500 chars (enforced by API)
    /// Assistant: max ~800 chars (200 tokens * ~4 chars/token)
    /// </summary>
    [Required]
    [MaxLength(1000)]
    public string Content { get; set; } = null!;

    /// <summary>
    /// UTC timestamp of message creation
    /// </summary>
    [Required]
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Message status: "sent", "delivered", "error"
    /// </summary>
    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "delivered";

    /// <summary>
    /// Token count for LLM responses (for cost tracking)
    /// Null for user messages
    /// </summary>
    public int? TokenCount { get; set; }

    /// <summary>
    /// JSON metadata: { "model": "gpt-6-luna", "latency_ms": 1234, "error": "..." }
    /// </summary>
    [Column(TypeName = "TEXT")]
    public string? Metadata { get; set; }

    /// <summary>
    /// Navigation property to session
    /// </summary>
    public ChatSessionEntity Session { get; set; } = null!;

    /// <summary>
    /// Navigation property to ratings (1:N)
    /// </summary>
    public List<MessageRatingEntity> Ratings { get; set; } = new();
}

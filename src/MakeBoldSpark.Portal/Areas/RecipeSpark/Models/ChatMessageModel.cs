using System.Text.Json.Serialization;

namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// DTO for chat message data
/// </summary>
public class ChatMessageModel
{
    /// <summary>
    /// Primary key - cryptographically secure random 32-char hex
    /// </summary>
    public string MessageId { get; set; } = null!;

    /// <summary>
    /// Foreign key to session
    /// </summary>
    public string SessionId { get; set; } = null!;

    /// <summary>
    /// Message role: "user" or "assistant"
    /// </summary>
    public string Role { get; set; } = null!;

    /// <summary>
    /// Message content (plain text)
    /// </summary>
    public string Content { get; set; } = null!;

    /// <summary>
    /// UTC timestamp of message creation
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Message status: "sent", "delivered", "error"
    /// </summary>
    public string Status { get; set; } = null!;

    /// <summary>
    /// Optional metadata (model, latency, tokens, etc.)
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, object>? Metadata { get; set; }
}

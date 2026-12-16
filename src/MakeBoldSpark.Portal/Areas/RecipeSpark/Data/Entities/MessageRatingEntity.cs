using System.ComponentModel.DataAnnotations;

namespace WebSpark.Portal.Areas.RecipeSpark.Data.Entities;

/// <summary>
/// User feedback on LLM response quality (thumbs up/down + optional text).
/// </summary>
public class MessageRatingEntity
{
    /// <summary>
    /// Primary key - auto-increment integer
    /// </summary>
    [Key]
    public int RatingId { get; set; }

    /// <summary>
    /// Foreign key to message being rated
    /// </summary>
    [Required]
    [MaxLength(32)]
    public string MessageId { get; set; } = null!;

    /// <summary>
    /// Foreign key to session (for analytics: ratings per session)
    /// </summary>
    [Required]
    [MaxLength(32)]
    public string SessionId { get; set; } = null!;

    /// <summary>
    /// Rating value: 1 (thumbs up), -1 (thumbs down)
    /// Using int for potential future expansion (1-5 stars)
    /// </summary>
    [Required]
    public int Rating { get; set; }

    /// <summary>
    /// Optional text feedback (if user provides details)
    /// </summary>
    [MaxLength(1000)]
    public string? FeedbackText { get; set; }

    /// <summary>
    /// UTC timestamp of rating submission
    /// </summary>
    [Required]
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// IP address for abuse detection (prevent spam ratings)
    /// </summary>
    [MaxLength(45)]
    public string? IpAddress { get; set; }

    /// <summary>
    /// Navigation property to message
    /// </summary>
    public ChatMessageEntity Message { get; set; } = null!;
}

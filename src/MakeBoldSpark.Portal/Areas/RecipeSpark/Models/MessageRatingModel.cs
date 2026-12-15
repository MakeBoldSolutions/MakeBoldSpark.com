namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// DTO for message rating data
/// </summary>
public class MessageRatingModel
{
    /// <summary>
    /// Primary key
    /// </summary>
    public int RatingId { get; set; }

    /// <summary>
    /// Foreign key to message
    /// </summary>
    public string MessageId { get; set; } = null!;

    /// <summary>
    /// Foreign key to session
    /// </summary>
    public string SessionId { get; set; } = null!;

    /// <summary>
    /// Rating value: 1 (thumbs up), -1 (thumbs down)
    /// </summary>
    public int Rating { get; set; }

    /// <summary>
    /// Optional text feedback
    /// </summary>
    public string? FeedbackText { get; set; }

    /// <summary>
    /// UTC timestamp of rating submission
    /// </summary>
    public DateTime Timestamp { get; set; }
}

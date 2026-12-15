namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// DTO for chat hint data
/// </summary>
public class ChatHintModel
{
    /// <summary>
    /// Primary key
    /// </summary>
    public int HintId { get; set; }

    /// <summary>
    /// Display label for hint button
    /// </summary>
    public string Label { get; set; } = null!;

    /// <summary>
    /// Suggested prompt text
    /// </summary>
    public string Prompt { get; set; } = null!;

    /// <summary>
    /// Hint category
    /// </summary>
    public string Category { get; set; } = null!;

    /// <summary>
    /// Display order priority
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Icon name for UI
    /// </summary>
    public string? Icon { get; set; }
}

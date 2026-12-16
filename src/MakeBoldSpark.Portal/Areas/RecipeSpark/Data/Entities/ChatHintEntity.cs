using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebSpark.Portal.Areas.RecipeSpark.Data.Entities;

/// <summary>
/// Pre-defined contextual prompts to help users start conversations.
/// </summary>
public class ChatHintEntity
{
    /// <summary>
    /// Primary key - auto-increment integer
    /// </summary>
    [Key]
    public int HintId { get; set; }

    /// <summary>
    /// Foreign key to recipe (nullable for global hints)
    /// Null = applies to all recipes
    /// Non-null = recipe-specific hint
    /// </summary>
    public int? RecipeId { get; set; }

    /// <summary>
    /// Display label for hint button (e.g., "Substitutions", "Timing")
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Label { get; set; } = null!;

    /// <summary>
    /// Suggested prompt text sent to LLM when user clicks hint
    /// Example: "What can I substitute for eggs in this recipe?"
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Prompt { get; set; } = null!;

    /// <summary>
    /// Hint category: "ingredient", "technique", "timing", "equipment", "nutrition"
    /// </summary>
    [Required]
    [MaxLength(30)]
    public string Category { get; set; } = null!;

    /// <summary>
    /// Display order priority (lower = shown first)
    /// </summary>
    public int Priority { get; set; } = 0;

    /// <summary>
    /// Icon name for UI (e.g., "swap", "clock", "info")
    /// </summary>
    [MaxLength(30)]
    public string? Icon { get; set; }

    /// <summary>
    /// Active/inactive flag for A/B testing or seasonal hints
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// JSON rules for when to show hint
    /// Example: { "min_servings": 4, "has_ingredient": "eggs", "difficulty": "hard" }
    /// </summary>
    [Column(TypeName = "TEXT")]
    public string? ContextRules { get; set; }
}

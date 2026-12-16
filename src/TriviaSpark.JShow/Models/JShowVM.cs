using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using TriviaSpark.JShow.Data;

namespace TriviaSpark.JShow.Models;
public class RoundVM
{
    public RoundVM()
    {
        Id = Guid.NewGuid().ToString();
    }
    [JsonPropertyName("id")]
    public string Id { get; set; }
    [JsonPropertyName("showid")]
    public string JShowId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = string.Empty;
    [JsonPropertyName("categories")]
    public List<CategoryVM> Categories { get; set; } = new();
}
public class CategoryVM
{
    public CategoryVM()
    {
    }

    public string Id { get; set; } = string.Empty;
    [JsonPropertyName("roundid")]
    public string RoundId { get; set; } = string.Empty;
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
    [JsonPropertyName("questions")]
    public List<QuestionVM> Questions { get; set; } = new();
}
public class QuestionVM
{
    public QuestionVM()
    {
    }
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("jshowid")]
    public string JShowId { get; set; } = string.Empty;

    [Display(Name = "Question")]
    [JsonPropertyName("question")]
    public string QuestionText { get; set; } = string.Empty;

    [Display(Name = "Answer")]
    [JsonPropertyName("answer")]
    public string Answer { get; set; } = string.Empty;

    [Display(Name = "Value")]
    [JsonPropertyName("value")]
    public int Value { get; set; }

    // Additional properties for context
    [Display(Name = "Show Number")]
    public int ShowNumber { get; set; }

    [Display(Name = "Theme")]
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = string.Empty;
    [Display(Name = "Air Date")]
    public string AirDate { get; set; } = string.Empty;

    [Display(Name = "Round")]
    [JsonPropertyName("round")]
    public string RoundName { get; set; } = string.Empty;

    [Display(Name = "Category")]
    [JsonPropertyName("category")]
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
}
public class JShowVM
{
    public JShowVM()
    {
    }
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;
    [JsonPropertyName("show_number")]
    public int ShowNumber { get; set; }
    [JsonPropertyName("air_date")]
    public string AirDate { get; set; } = string.Empty;
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = string.Empty;
    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
    [JsonPropertyName("type")]
    public JShowType Type { get; set; }
    [JsonPropertyName("rounds")]
    public Rounds? Rounds { get; set; }
    public bool IsLoaded { get; set; }
}
public class Rounds
{
    [JsonPropertyName("jeopardy")]
    public RoundVM Jeopardy { get; set; } = new();

    [JsonPropertyName("double_jeopardy")]
    public RoundVM DoubleJeopardy { get; set; } = new();

    [JsonPropertyName("final_jeopardy")]
    public FinalJeopardy FinalJeopardy { get; set; } = new();
}

public class FinalJeopardy
{
    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("question")]
    public string QuestionText { get; set; } = string.Empty;

    [JsonPropertyName("answer")]
    public string Answer { get; set; } = string.Empty;
}


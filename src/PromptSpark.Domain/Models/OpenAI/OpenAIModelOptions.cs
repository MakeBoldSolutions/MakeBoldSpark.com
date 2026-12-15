namespace PromptSpark.Domain.Models.OpenAI;

public static class ModelProfiles
{
    public const string PromptSparkChat = nameof(PromptSparkChat);
    public const string RecipeChat = nameof(RecipeChat);
    public const string RecipeGeneration = nameof(RecipeGeneration);
    public static IReadOnlyList<string> All { get; } = [PromptSparkChat, RecipeChat, RecipeGeneration];
}

public sealed class OpenAIModelOptions
{
    public Dictionary<string, ModelProfileOptions> Profiles { get; set; } = [];
}

public sealed class ModelProfileOptions
{
    public string? Model { get; set; }
    public string? ReasoningEffort { get; set; }
    public int? MaxCompletionTokens { get; set; }
    // Temperature [0,2], TopP (0,1], FrequencyPenalty [-2,2]; unsupported fields are omitted.
    public double? Temperature { get; set; }
    public double? TopP { get; set; }
    public double? FrequencyPenalty { get; set; }
}

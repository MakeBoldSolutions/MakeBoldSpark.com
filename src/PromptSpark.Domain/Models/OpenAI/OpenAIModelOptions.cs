namespace PromptSpark.Domain.Models.OpenAI;

public static class ModelProfiles
{
    public const string PromptSparkChat = nameof(PromptSparkChat);
    public const string RecipeChat = nameof(RecipeChat);
    public const string RecipeGeneration = nameof(RecipeGeneration);
    public const string Conversation = nameof(Conversation);
    public const string Interactive = nameof(Interactive);
    public const string Task = nameof(Task);
    public static IReadOnlyList<string> All { get; } =
        [PromptSparkChat, RecipeChat, RecipeGeneration, Conversation, Interactive, Task];

    /// <summary>The stored prompt that also drives structured recipe generation.</summary>
    public const int RecipeDefinitionId = 8;

    /// <summary>The profile for chatting with or evaluating a stored prompt. One without a workload uses the general chat profile.</summary>
    public static string For(DefinitionDto definition) => definition.Workload switch
    {
        AiWorkload.Conversation => Conversation,
        AiWorkload.Interactive => Interactive,
        AiWorkload.Task => Task,
        _ => PromptSparkChat
    };

    /// <summary>Conversation calls use their own HTTP client, where the host applies their daily limit.</summary>
    public static string HttpClientName(string profile) =>
        profile == Conversation ? ConversationHttpClient : DefaultHttpClient;
    public const string DefaultHttpClient = "HttpClientService";
    public const string ConversationHttpClient = "HttpClientService.Conversation";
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

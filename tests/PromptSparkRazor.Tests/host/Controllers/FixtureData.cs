using PromptSpark.Domain.Models;
using PromptSpark.Domain.PromptSparkChat;

namespace PromptSparkRazor.TestHost.Controllers;

internal static class FixtureData
{
    public const string WorkflowFileName = "Fixture_Workflow.json";

    public static DefinitionResponseDto Response => new()
    {
        GPTName = "Fixture Assistant",
        SystemResponse = "A rendered fixture response.",
        SystemPrompt = "Be concise and helpful.",
        UserPrompt = "How does the read-only preview work?",
        UserExpectedResponse = "It renders actual templates with isolated fixtures.",
        MessageType = "fixture",
        Model = "fixture-model",
        Temperature = "0.2",
        OutputType = OutputType.Markdown,
        ResponseId = 31,
        UserPromptId = 17,
        DefinitionId = 7,
        TotalTokens = 42,
        PromptTokens = 12,
        CompletionTokens = 30,
        TimeMS = 85,
        Created = DateTime.UtcNow,
        Updated = DateTime.UtcNow
    };

    public static DefinitionDto Definition => new()
    {
        DefinitionId = 7,
        Name = "Fixture Spark",
        UrlEncodedName = "Fixture%20Spark",
        Description = "Read-only Razor fixture definition.",
        Prompt = "Answer using the supplied fixture data.",
        DefinitionType = "Fixture",
        DefinitionTypes = ["Fixture", "Guide"],
        OutputType = OutputType.Markdown,
        Model = "fixture-model",
        Temperature = "0.2",
        DefinitionResponses = [Response]
    };

    public static UserPromptDto UserPrompt => new()
    {
        UserPromptId = 17,
        UserPrompt = "A representative fixture prompt used only for rendering.",
        UserExpectedResponse = "A representative fixture answer.",
        DefinitionType = "Fixture",
        DefinitionTypes = ["Fixture", "Guide"],
        DefinitionResponses = [Response],
        Created = DateTime.UtcNow.AddDays(-1),
        Updated = DateTime.UtcNow
    };

    public static DefinitionTypeDto DefinitionType => new()
    {
        DefinitionType = "Fixture",
        Description = "Synthetic template data for read-only Razor render verification.",
        OutputType = OutputType.Markdown,
        Definitions = [Definition],
        Prompts = [UserPrompt],
        CurrentUserPromptId = UserPrompt.UserPromptId
    };

    public static IReadOnlyList<DefinitionDto> Definitions => [Definition, new()
    {
        DefinitionId = 8,
        Name = "Guide Spark",
        UrlEncodedName = "Guide%20Spark",
        Description = "A second fixture variant.",
        DefinitionType = "Guide",
        DefinitionTypes = ["Fixture", "Guide"],
        OutputType = OutputType.Text,
        Model = "fixture-model",
        Temperature = "0.4",
        DefinitionResponses = [Response]
    }];

    public static IReadOnlyList<DefinitionTypeDto> DefinitionTypes => [DefinitionType, new()
    {
        DefinitionType = "Guide",
        Description = "Another fixture category.",
        OutputType = OutputType.Text,
        Definitions = [Definitions[1]],
        Prompts = [UserPrompt]
    }];

    public static IReadOnlyList<UserPromptDto> UserPrompts => [UserPrompt];
    public static IReadOnlyList<DefinitionResponseDto> Responses => [Response];

    public static Workflow Workflow => new()
    {
        WorkFlowFileName = WorkflowFileName,
        StartNode = "start",
        Nodes =
        [
            new Node
            {
                Id = "start",
                Question = "Which fixture path should be rendered?",
                Answers = [new Answer { Response = "Show the preview.", NextNode = "finish" }]
            },
            new Node
            {
                Id = "finish",
                Question = "Did the template render?",
                Answers = [new Answer { Response = "Yes, with isolated fixture data." }]
            }
        ]
    };

    public static Node Node => Workflow.Nodes[0];
    public static EditNodeViewModel EditNode => new(Node, Workflow.WorkFlowFileName ?? WorkflowFileName);
}
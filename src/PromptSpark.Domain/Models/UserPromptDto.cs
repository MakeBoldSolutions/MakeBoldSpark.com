namespace PromptSpark.Domain.Models;

public class UserPromptDto
{
    public int UserPromptId { get; set; }
    public string UserPrompt { get; set; } = string.Empty;
    public string DefinitionType { get; set; } = string.Empty;
    public string UserExpectedResponse { get; set; } = string.Empty;
    public List<string> DefinitionTypes { get; set; } = ["Wichita"];
    public DateTime Created { get; set; }
    public DateTime Updated { get; set; }
    public List<DefinitionResponseDto> DefinitionResponses { get; set; } = [];
}

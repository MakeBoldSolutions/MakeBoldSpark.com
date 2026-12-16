namespace PromptSpark.Domain.Models;
public class DefinitionResponseDto
{
    public string GPTName { get; set; } = string.Empty;
    public string SystemResponse { get; set; } = string.Empty;
    public DateTime Created { get; set; }
    public DateTime Updated { get; set; }
    public long TimeMS { get; set; }
    public int TotalTokens { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public string SystemPrompt { get; set; } = string.Empty;
    public string MessageType { get; set; } = "Wichita";
    public string Role { get; set; } = "system";
    public string Temperature { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int ResponseId { get; set; }
    public string UserPrompt { get; set; } = string.Empty;
    public OutputType OutputType { get; set; }
    public string GPTDescription { get; set; } = string.Empty;
    public string UserExpectedResponse { get; set; } = string.Empty;
    public int UserPromptId { get; set; }
    public int DefinitionId { get; set; }
    public override string ToString()
    {
        return $"<dl><dt>Model</dt><dd>{Model}</dd><dt>Temperature</dt><dd>{Temperature}</dd><dt>System Prompt</dt><dd>{SystemPrompt}</dd></dl>";
    }
}

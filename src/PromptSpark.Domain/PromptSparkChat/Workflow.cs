using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PromptSpark.Domain.PromptSparkChat;
public enum MessageType
{
    EngageChatAgent,
    ReceiveAdaptiveCard,
    ReceiveMessage
}
public class FlexibleStringConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            return reader.GetInt32().ToString();
        }
        else if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString() ?? string.Empty;
        }
        throw new JsonException("Unexpected token type for Id property.");
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
public interface IWorkflowService
{
    Workflow LoadWorkflow();
    Workflow LoadWorkflow(string fileName);
    Node? GetNodeById(string nodeId);
    void AddNode(Node newNode);
    void AddNode(Node newNode, string fileName);
    void UpdateNode(Node updatedNode);
    void UpdateNode(Node updatedNode, string fileName);
    void DeleteNode(string nodeId);
    void DeleteNode(string nodeId, string fileName);
    void SaveWorkflow(Workflow workflow);
    List<string> ListAvailableWorkflows();
}

public class WorkflowOptions
{
    public string FilePath { get; set; } = "wwwroot/workflow.json";  // Default workflow file
    public string DirectoryPath { get; set; } = "wwwroot/workflows";  // Directory for workflow files
}

public class Conversation
{
    public Conversation()
    {

    }
    public Conversation(Workflow workflow, string conversationId, string? userName)
    {
        UserName = userName ?? "Anonymous";
        ConversationId = conversationId;
        Workflow = workflow;
        CurrentNodeId = workflow.StartNode;
    }

    public List<ChatEntry> ChatHistory { get; set; } = [];
    public string ConversationId { get; set; } = string.Empty;
    public string CurrentNodeId { get; set; } = string.Empty;
    public string PromptName { get; set; } = "helpful";
    public DateTime StartDate { get; set; } = DateTime.Now;
    public string UserName { get; set; } = string.Empty;
    public Workflow Workflow { get; set; } = new();
}

public class ChatEntry
{
    public string BotResponse { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string User { get; set; } = string.Empty;
    public string UserMessage { get; set; } = string.Empty;
}

public class Workflow
{

    [JsonPropertyName("nodes")]
    public List<Node> Nodes { get; set; } = new();
    [JsonPropertyName("startNode")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string StartNode { get; set; } = string.Empty;
    [JsonPropertyName("workflowId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string WorkflowId { get; set; } = string.Empty;
    [JsonPropertyName("workflowName")]
    public string WorkFlowName { get; set; } = "workflow";
    public string? WorkFlowFileName { get; internal set; }
}
public class EditNodeViewModel : Node
{
    public EditNodeViewModel()
    {

    }
    public EditNodeViewModel(Node node, string filename)
    {
        Id = node.Id;
        Question = node.Question;
        Answers = node.Answers;
        FileName = filename;
    }

    public string FileName { get; set; } = string.Empty;
}
public class Node
{

    [JsonPropertyName("answers")]
    public List<Answer> Answers { get; set; } = new();
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("question")]
    public string Question { get; set; } = string.Empty;
}

public class Answer
{

    [JsonPropertyName("nextNode")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string NextNode { get; set; } = string.Empty;
    [JsonPropertyName("response")]
    public string Response { get; set; } = string.Empty;
    [JsonPropertyName("system")]
    public string SystemPrompt { get; set; } = "You are a chat agent";
}
public class OptionResponse
{
    [JsonPropertyName("response")]
    public string Response { get; set; } = string.Empty;
}

public class WorkflowNodeResponse
{

    [JsonPropertyName("answers")]
    public List<AnswerOption> Answers { get; set; } = new();
    [JsonPropertyName("question")]
    public string Question { get; set; } = string.Empty;
}

public class AnswerOption
{

    [JsonPropertyName("link")]
    public string Link { get; set; } = string.Empty;
    [JsonPropertyName("response")]
    public string Response { get; set; } = string.Empty;
}

using Microsoft.Extensions.Options;
using System.Text.Json;

namespace PromptSpark.Domain.PromptSparkChat;

/// <summary>Edits a named workflow atomically; no mutable file selection is shared across users.</summary>
public sealed class WorkflowService(IOptions<WorkflowOptions> options, JsonSerializerOptions json) : IWorkflowService
{
    private readonly object sync = new();
    private string DirectoryPath => Path.GetFullPath(options.Value.DirectoryPath);
    private string Resolve(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains('/') || fileName.Contains('\\') || fileName != Path.GetFileName(fileName) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a workflow JSON file name.", nameof(fileName));
        return Path.Combine(DirectoryPath, fileName);
    }
    public Workflow LoadWorkflow() => LoadWorkflow("workflow.json");
    public Workflow LoadWorkflow(string fileName)
    {
        lock (sync)
        {
            var workflow = JsonSerializer.Deserialize<Workflow>(File.ReadAllText(Resolve(fileName)), json)
                ?? throw new InvalidOperationException("The workflow could not be loaded.");
            workflow.WorkFlowName = Path.GetFileNameWithoutExtension(fileName);
            workflow.WorkFlowFileName = fileName;
            return workflow;
        }
    }
    public List<string> ListAvailableWorkflows()
    {
        lock (sync) return Directory.Exists(DirectoryPath) ? Directory.GetFiles(DirectoryPath, "*.json").Select(path => Path.GetFileName(path)!).Order().ToList() : [];
    }
    public Node? GetNodeById(string nodeId) => LoadWorkflow().Nodes.Find(node => node.Id == nodeId);
    public void AddNode(Node node) => AddNode(node, "workflow.json");
    public void UpdateNode(Node node) => UpdateNode(node, "workflow.json");
    public void DeleteNode(string id) => DeleteNode(id, "workflow.json");
    public void AddNode(Node node, string fileName) => Edit(fileName, workflow =>
    {
        if (string.IsNullOrWhiteSpace(node.Id) || workflow.Nodes.Any(existing => existing.Id == node.Id))
            throw new ArgumentException("Choose a unique node ID.");
        workflow.Nodes.Add(node);
    });
    public void UpdateNode(Node node, string fileName) => Edit(fileName, workflow =>
    {
        var index = workflow.Nodes.FindIndex(existing => existing.Id == node.Id);
        if (index < 0) throw new ArgumentException("The node does not exist.");
        workflow.Nodes[index] = node;
    });
    public void DeleteNode(string id, string fileName) => Edit(fileName, workflow =>
    {
        if (id == workflow.StartNode) throw new ArgumentException("The start node must remain in the workflow.");
        workflow.Nodes.RemoveAll(node => node.Id == id);
        foreach (var node in workflow.Nodes) node.Answers.RemoveAll(answer => answer.NextNode == id);
    });
    private void Edit(string fileName, Action<Workflow> edit)
    {
        lock (sync) { var workflow = LoadWorkflow(fileName); edit(workflow); SaveWorkflow(workflow); }
    }
    public void SaveWorkflow(Workflow workflow)
    {
        lock (sync)
        {
            var fileName = string.IsNullOrWhiteSpace(workflow.WorkFlowFileName) ? "workflow.json" : workflow.WorkFlowFileName;
            var path = Resolve(fileName);
            Directory.CreateDirectory(DirectoryPath);
            var temporaryPath = Path.Combine(DirectoryPath, $".{Guid.NewGuid():N}.tmp");
            try { File.WriteAllText(temporaryPath, JsonSerializer.Serialize(workflow, json)); File.Move(temporaryPath, path, overwrite: true); }
            finally { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); }
        }
    }
}

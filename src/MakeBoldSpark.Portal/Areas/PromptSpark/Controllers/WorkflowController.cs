using PromptSpark.Domain.PromptSparkChat;

namespace WebSpark.Portal.Areas.PromptSpark.Controllers;

public class WorkflowController(IWorkflowService _workflowService) : PromptSparkBaseController
{
    public IActionResult AddNode(string fileName)
    {
        ViewBag.FileName = fileName; // Pass the fileName to the view for reference
        return View(new Node());
    }

    [HttpPost]
    public IActionResult AddNode(Node newNode, string fileName)
    {
        _workflowService.AddNode(newNode, fileName);
        return RedirectToAction("Details", new { fileName });  // Redirect to the Details view for the current workflow
    }

    // Talk through a workflow; the page also links to its map, outline and editor
    public IActionResult Chat(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return RedirectToAction("Index");
        try { return View(_workflowService.LoadWorkflow(fileName)); }
        catch (Exception exception) when (exception is FileNotFoundException or ArgumentException)
        { return NotFound("Workflow file not found."); }
    }

    [HttpGet, ActionName("DeleteNode")]
    public IActionResult ConfirmDeleteNode(string id, string fileName)
    {
        ViewBag.FileName = fileName;
        var node = _workflowService.LoadWorkflow(fileName).Nodes.FirstOrDefault(node => node.Id == id);
        return node is null ? NotFound() : View("DeleteNode", node);
    }

    [HttpPost]
    public IActionResult DeleteNode(string id, string fileName)
    {
        _workflowService.DeleteNode(id, fileName);
        return RedirectToAction("Details", new { fileName });  // Redirect to Details after deletion
    }

    // Display details of a specific workflow
    public IActionResult Details(string fileName)
    {
        try
        {
            var workflow = _workflowService.LoadWorkflow(fileName);
            return View(workflow);  // This view will show details for the selected workflow
        }
        catch (FileNotFoundException)
        {
            return NotFound("Workflow file not found.");
        }
    }

    [HttpPost]
    public IActionResult EditNode(EditNodeViewModel updatedNode)
    {
        var workflow = _workflowService.LoadWorkflow(updatedNode.FileName);

        var node = workflow.Nodes.FirstOrDefault(n => n.Id == updatedNode.Id);
        if (node == null)
        {
            return NotFound();
        }

        // Update node properties
        node.Question = updatedNode.Question;
        node.Answers = (updatedNode.Answers ?? []).Where(answer => !string.IsNullOrWhiteSpace(answer.Response)).ToList();
        foreach (var answer in node.Answers) answer.NextNode ??= string.Empty;

        _workflowService.UpdateNode(node, updatedNode.FileName);

        return RedirectToAction("Details", new { fileName = updatedNode.FileName });
    }

    public IActionResult EditNode(string id, string fileName)
    {
        var workflow = _workflowService.LoadWorkflow(fileName);
        var node = workflow.Nodes.FirstOrDefault(n => n.Id == id);

        if (node == null)
        {
            return NotFound();
        }
        var viewModel = new EditNodeViewModel(node, fileName);
        return View(viewModel);
    }

    // View to display the flowchart
    public IActionResult Flowchart(string fileName)
    {
        return View("Flowchart", fileName);
    }

    // API endpoint to get workflow data as JSON
    [HttpGet]
    public IActionResult GetWorkflowData(string fileName)
    {
        var workflow = _workflowService.LoadWorkflow(fileName);
        return Json(workflow);
    }

    // List all available workflows
    public IActionResult Index()
    {
        var workflows = _workflowService.ListAvailableWorkflows();
        return View(workflows);  // This view will list all workflow files
    }

    // Display a tree view for the workflow
    public IActionResult Tree(string fileName)
    {
        var workflow = _workflowService.LoadWorkflow(fileName);
        return View(workflow);
    }

    // API endpoint to return list of string with all available workflows
    [HttpGet]
    public IActionResult Workflows()
    {
        var workflows = _workflowService.ListAvailableWorkflows();
        return Json(workflows);
    }
}

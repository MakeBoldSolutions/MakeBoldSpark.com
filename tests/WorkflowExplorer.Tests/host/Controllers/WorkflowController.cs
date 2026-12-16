using Microsoft.AspNetCore.Mvc;

namespace WorkflowExplorer.TestHost.Controllers;

// A read-only data adapter, not the production controller or application.
[Area("PromptSpark")]
public sealed class WorkflowController(IWebHostEnvironment environment) : Controller
{
    public IActionResult Index() => Content("Workflow list test fixture");

    public IActionResult Flowchart(string fileName) => View((object)fileName);

    public IActionResult GetWorkflowData(string fileName)
    {
        // Never permit paths supplied by a test request to select arbitrary files.
        if (fileName != "chatassistant.json") return NotFound();
        var path = Path.Combine(environment.WebRootPath, "workflows", "chatassistant.json");
        return PhysicalFile(path, "application/json");
    }
}
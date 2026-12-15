using Microsoft.AspNetCore.Mvc;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;

namespace PromptSparkRazor.TestHost.Controllers;

[Area("PromptSpark")]
public sealed class HomeController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/Home/Index.cshtml");
    public IActionResult KitchenSink() => View("~/Areas/PromptSpark/Views/Home/KitchenSink.cshtml", "Fixture content for the PromptSpark kitchen sink.");
    public IActionResult LearnMore() => View("~/Areas/PromptSpark/Views/Home/LearnMore.cshtml");
    public IActionResult PageDisplay() => View("~/Areas/PromptSpark/Views/Home/PageDisplay.cshtml", "Fixture page display");
    public IActionResult Privacy() => View("~/Areas/PromptSpark/Views/Home/Privacy.cshtml");
    public IActionResult TestOnPageNavigation() => View("~/Areas/PromptSpark/Views/Home/TestOnPageNavigation.cshtml");
}

[Area("PromptSpark")]
public sealed class ExplorerController : Controller
{
    public IActionResult Index(string? scenario = null)
    {
        if (scenario == "error")
        {
            ViewData["HasError"] = true;
            ViewData["ErrorMessage"] = "Fixture-only library load error.";
        }
        var types = scenario is "empty" or "error"
            ? Array.Empty<DefinitionTypeDto>()
            : FixtureData.DefinitionTypes;
        return View("~/Areas/PromptSpark/Views/Explorer/Index.cshtml", types);
    }
    public IActionResult Create() { ViewBag.AvailableTypes = new List<string> { "Fixture", "Guide" }; return View("~/Areas/PromptSpark/Views/Explorer/Create.cshtml", FixtureData.UserPrompt); }
    public IActionResult Details() => View("~/Areas/PromptSpark/Views/Explorer/Details.cshtml", FixtureData.DefinitionType);
    public IActionResult SparkError() { ViewBag.ErrorMessage = "Fixture-only rendering state."; ViewBag.SparkName = "Fixture Spark"; return View("~/Areas/PromptSpark/Views/Explorer/SparkError.cshtml"); }
}

[Area("PromptSpark")]
public sealed class ChatCompletionController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/ChatCompletion/Index.cshtml", FixtureData.Definition);
    public IActionResult Enhanced() => View("~/Areas/PromptSpark/Views/ChatCompletion/Enhanced.cshtml", FixtureData.Definition);
    public IActionResult PickDefinition() => View("~/Areas/PromptSpark/Views/ChatCompletion/PickDefinition.cshtml", FixtureData.Definitions);
    public IActionResult Variant() => View("~/Areas/PromptSpark/Views/ChatCompletion/Variant.cshtml", FixtureData.Definition);
}

[Area("PromptSpark")]
public sealed class EnhancedChatCompletionController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/EnhancedChatCompletion/PickDefinition.cshtml", FixtureData.Definitions);
    public IActionResult PickDefinition() => View("~/Areas/PromptSpark/Views/EnhancedChatCompletion/PickDefinition.cshtml", FixtureData.Definitions);
    public IActionResult Variant() => View("~/Areas/PromptSpark/Views/EnhancedChatCompletion/Variant.cshtml", FixtureData.Definition);
}

[Area("PromptSpark")]
public sealed class EnhancedChatController : Controller
{
    // The production navigation JSON links to this legacy route; render the active template.
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/EnhancedChatCompletion/PickDefinition.cshtml", FixtureData.Definitions);
}

[Area("PromptSpark")]
public sealed class DefinitionsController : Controller
{
    public IActionResult Index()
    {
        ViewData["ModelChecks"] = new Dictionary<int, DefinitionModelCheck>
        {
            [7] = new(true, "PromptSparkChat", "gpt-6-luna", "none", 4096, "gpt-6-luna", null),
            [8] = new(false, "RecipeGeneration", null, null, null, "gpt-6-luna", "Unsupported fixture model.")
        };
        return View("~/Areas/PromptSpark/Views/Definitions/Index.cshtml", FixtureData.Definitions);
    }
    public IActionResult Details() => View("~/Areas/PromptSpark/Views/Definitions/Details.cshtml", FixtureData.Definition);
    public IActionResult Edit() => View("~/Areas/PromptSpark/Views/Definitions/Edit.cshtml", FixtureData.Definition);
    public IActionResult Delete() => View("~/Areas/PromptSpark/Views/Definitions/Delete.cshtml", FixtureData.Definition);
    public IActionResult Refresh() => View("~/Areas/PromptSpark/Views/Definitions/Refresh.cshtml");
}

[Area("PromptSpark")]
public sealed class DefinitionTypesController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/DefinitionTypes/Index.cshtml", FixtureData.DefinitionTypes);
    public IActionResult Details() => View("~/Areas/PromptSpark/Views/DefinitionTypes/Details.cshtml", FixtureData.DefinitionType);
    public IActionResult Edit() => View("~/Areas/PromptSpark/Views/DefinitionTypes/Edit.cshtml", FixtureData.DefinitionType);
    public IActionResult Delete() => View("~/Areas/PromptSpark/Views/DefinitionTypes/Delete.cshtml", FixtureData.DefinitionType);
    public IActionResult Refresh() => View("~/Areas/PromptSpark/Views/DefinitionTypes/Refresh.cshtml", FixtureData.DefinitionType);
}

[Area("PromptSpark")]
public sealed class ResponsesController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/Responses/Index.cshtml", FixtureData.Responses);
    public IActionResult Create() => View("~/Areas/PromptSpark/Views/Responses/Create.cshtml", FixtureData.Response);
    public IActionResult Details() => View("~/Areas/PromptSpark/Views/Responses/Details.cshtml", FixtureData.Response);
    public IActionResult Edit() => View("~/Areas/PromptSpark/Views/Responses/Edit.cshtml", FixtureData.Response);
    public IActionResult Delete() => View("~/Areas/PromptSpark/Views/Responses/Delete.cshtml", FixtureData.Response);
}

[Area("PromptSpark")]
public sealed class UserPromptsController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/UserPrompts/Index.cshtml", FixtureData.UserPrompts);
    public IActionResult Details() => View("~/Areas/PromptSpark/Views/UserPrompts/Details.cshtml", FixtureData.UserPrompt);
    public IActionResult Edit() => View("~/Areas/PromptSpark/Views/UserPrompts/Edit.cshtml", FixtureData.UserPrompt);
    public IActionResult Delete() => View("~/Areas/PromptSpark/Views/UserPrompts/Delete.cshtml", FixtureData.UserPrompt);
}

[Area("PromptSpark")]
public sealed class WorkflowController : Controller
{
    public IActionResult Index() => View("~/Areas/PromptSpark/Views/Workflow/Index.cshtml", new List<string> { FixtureData.Workflow.WorkFlowFileName ?? FixtureData.WorkflowFileName });
    public IActionResult Chat() => View("~/Areas/PromptSpark/Views/Workflow/Chat.cshtml", FixtureData.Workflow);
    public IActionResult AddNode() { ViewBag.FileName = FixtureData.Workflow.WorkFlowFileName; return View("~/Areas/PromptSpark/Views/Workflow/AddNode.cshtml", FixtureData.Node); }
    public IActionResult DeleteNode() => View("~/Areas/PromptSpark/Views/Workflow/DeleteNode.cshtml", FixtureData.Node);
    public IActionResult Details() => View("~/Areas/PromptSpark/Views/Workflow/Details.cshtml", FixtureData.Workflow);
    public IActionResult EditNode() => View("~/Areas/PromptSpark/Views/Workflow/EditNode.cshtml", FixtureData.EditNode);
    public IActionResult Flowchart() => View("~/Areas/PromptSpark/Views/Workflow/Flowchart.cshtml", FixtureData.Workflow.WorkFlowFileName);
    public IActionResult Tree() => View("~/Areas/PromptSpark/Views/Workflow/Tree.cshtml", FixtureData.Workflow);
}

[Area("PromptSpark")]
public sealed class SharedController : Controller
{
    public IActionResult ConfirmRefresh() => View("~/Areas/PromptSpark/Views/Shared/ConfirmRefresh.cshtml", (object)"7");
    public IActionResult Error() => View("~/Areas/PromptSpark/Views/Shared/Error.cshtml", new MakeBoldSpark.Core.Models.ViewModels.ErrorViewModel { RequestId = "fixture-request" });
    public new IActionResult NotFound() => View("~/Areas/PromptSpark/Views/Shared/NotFound.cshtml");
}

[ApiController]
public sealed class PartialFixtureController : Controller
{
    [HttpGet("/__partial/{name}")]
    public IActionResult Render(string name)
    {
        var view = name switch
        {
            "navigation" => "~/Areas/PromptSpark/Views/Shared/_Navigation.cshtml",
            "footer" => "~/Areas/PromptSpark/Views/Shared/_footer.cshtml",
            "footer-scripts" => "~/Areas/PromptSpark/Views/Shared/_footer_scripts.cshtml",
            "validation" => "~/Areas/PromptSpark/Views/Shared/_ValidationScriptsPartial.cshtml",
            "user-prompt-detail" => "~/Areas/PromptSpark/Views/Shared/_UserPromptDetail.cshtml",
            "definition-responses" => "~/Areas/PromptSpark/Views/Definitions/_DefinitionResponseDtosPartial.cshtml",
            "gpt-responses" => "~/Areas/PromptSpark/Views/Definitions/_GPTResponsesPartial.cshtml",
            "tree-node" => "~/Areas/PromptSpark/Views/Workflow/_TreeNode.cshtml",
            _ => string.Empty
        };
        if (string.IsNullOrEmpty(view))
        {
            return NotFound($"Unknown fixture partial '{name}'.");
        }

        object? model = name switch
        {
            "user-prompt-detail" => FixtureData.UserPrompt,
            "definition-responses" or "gpt-responses" => FixtureData.Responses.ToList(),
            // The complete Tree page exercises recursion; the standalone partial uses a leaf
            // node so its nested partial reference does not depend on an area view route.
            "tree-node" => FixtureData.Workflow.Nodes[1],
            _ => null
        };
        if (name == "tree-node")
        {
            ViewData["Workflow"] = FixtureData.Workflow;
            ViewData["VisitedNodes"] = new List<string>();
        }
        return PartialView(view, model);
    }
}

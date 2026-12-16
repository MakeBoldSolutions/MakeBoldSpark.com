namespace WebSpark.Portal.Areas.PromptSpark.Controllers;

public class HomeController : PromptSparkBaseController
{
    public IActionResult Index()
    {
        ViewData["Title"] = "PromptSpark - AI Chat & Prompt Engineering";
        ViewData["Description"] = "Explore AI-powered conversations with GPT models, manage prompts, and experience advanced chat completions with streaming responses.";
        ViewData["Keywords"] = "promptspark,ai chat,openai,gpt,semantic kernel,prompt engineering,chat completion,streaming";
        return View();
    }
    public IActionResult LearnMore()
    {
        ViewData["Title"] = "Learn More - PromptSpark";
        ViewData["Description"] = "Discover how PromptSpark leverages Microsoft Semantic Kernel and OpenAI GPT models for intelligent conversations and prompt engineering.";
        ViewData["Keywords"] = "learn about promptspark,semantic kernel,gpt models,ai features,prompt library";
        return View();
    }

    public IActionResult KitchenSink()
    {
        ViewData["Title"] = "Kitchen Sink - PromptSpark Components";
        ViewData["Description"] = "Component showcase for PromptSpark UI patterns and design elements.";
        ViewData["NoIndex"] = true;
        return View();
    }
    // Workflow Chat now lives with the workflows; keep existing links working.
    public IActionResult Chat() => RedirectToAction("Index", "Workflow");
}

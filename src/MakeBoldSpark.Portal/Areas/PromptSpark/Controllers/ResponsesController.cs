using PromptSpark.Domain.Models;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Areas.PromptSpark.Controllers;

[Authorize]
public class ResponsesController(IResponseService responseService) : PromptSparkBaseController
{

    // GET: Responses/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: Responses/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("DefinitionId,UserPromptId,SystemResponse,OutputType")] DefinitionResponseDto gPTResponse)
    {
        if (gPTResponse.DefinitionId <= 0)
            ModelState.AddModelError(nameof(gPTResponse.DefinitionId), "Choose a valid Spark variant ID.");
        if (gPTResponse.UserPromptId <= 0)
            ModelState.AddModelError(nameof(gPTResponse.UserPromptId), "Choose a valid user prompt ID.");
        if (!Enum.IsDefined(gPTResponse.OutputType))
            ModelState.AddModelError(nameof(gPTResponse.OutputType), "Choose a valid output type.");
        if (ModelState.IsValid)
        {
            try
            {
                await responseService.AddResponseAsync(gPTResponse);
            }
            catch (ArgumentException ex)
            {
                ModelState.AddModelError(ex.ParamName ?? string.Empty, ex.Message);
                return View(gPTResponse);
            }
            return RedirectToAction(nameof(Index));
        }
        return View(gPTResponse);
    }

    // GET: Responses/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var gPTResponse = await responseService.GetResponseByIdAsync(id);
        if (gPTResponse == null)
        {
            return NotFound();
        }

        return View(gPTResponse);
    }

    // POST: Responses/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        if (await responseService.GetResponseByIdAsync(id) is null)
            return NotFound();
        await responseService.DeleteResponseAsync(id);
        return RedirectToAction(nameof(Index));
    }

    // GET: Responses/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var gPTResponse = await responseService.GetResponseByIdAsync(id);
        if (gPTResponse == null)
        {
            return NotFound();
        }

        return View(gPTResponse);
    }

    // GET: Responses/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var gPTResponse = await responseService.GetResponseByIdAsync(id);
        if (gPTResponse == null)
        {
            return NotFound();
        }
        return View(gPTResponse);
    }

    // POST: Responses/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id,
        [Bind("ResponseId,SystemResponse,OutputType")] DefinitionResponseDto gPTResponse)
    {
        if (id != gPTResponse.ResponseId)
        {
            return NotFound();
        }

        if (!Enum.IsDefined(gPTResponse.OutputType))
            ModelState.AddModelError(nameof(gPTResponse.OutputType), "Choose a valid output type.");

        if (ModelState.IsValid)
        {
            try
            {
                await responseService.UpdateResponseAsync(gPTResponse);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!responseService.ResponseExists(gPTResponse.ResponseId))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(gPTResponse);
    }

    // GET: Responses
    public async Task<IActionResult> Index()
    {
        try
        {
            var list = await responseService.GetAllResponsesAsync();
            return View(list);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return View(new List<DefinitionResponseDto>());
        }
    }
}

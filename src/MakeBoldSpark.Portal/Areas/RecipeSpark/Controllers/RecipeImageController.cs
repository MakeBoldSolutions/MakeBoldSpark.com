using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Areas.RecipeSpark.Controllers;

public class RecipeImageFileModel : RecipeImageModel
{
    public IFormFile? UploadedImage { get; set; }
}


/// <summary>
/// RecipeImageController
/// </summary>
/// <remarks>
/// RecipeImageController Constructor
/// </remarks>
/// <param name="_recipeService"></param>
/// <param name="_recipeImageService"></param>
public class RecipeImageController(
    IRecipeService _recipeService,
    IRecipeImageService _recipeImageService) : RecipeBaseController
{
    /// <summary>
    /// Index Page
    /// </summary>
    /// <returns></returns>
    public IActionResult Index()
    {
        var recipeImages = _recipeImageService.GetRecipeImages();
        return View(recipeImages);
    }

    /// <summary>
    /// Details page
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public IActionResult Details(int id)
    {
        var recipeImage = _recipeImageService.GetRecipeImageById(id);
        if (recipeImage == null)
        {
            return NotFound();
        }

        return View(recipeImage);
    }

    /// <summary>
    /// Create RecipeImage Page
    /// </summary>
    /// <returns></returns>
    public async Task<IActionResult> Create()
    {
        ViewBag.Recipes = await _recipeService.GetAsync(HttpContext.RequestAborted);
        return View(new RecipeImageFileModel());
    }

    /// <summary>
    /// Post Create RecipeImage 
    /// </summary>
    /// <param name="recipeImageModel"></param>
    /// <returns></returns>
    [Authorize(Roles = AdminAccess.Role)]
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024)]
    public async Task<IActionResult> Create(RecipeImageFileModel recipeImageModel)
    {
        var ct = HttpContext.RequestAborted;
        var upload = recipeImageModel.UploadedImage;
        if (upload is null || upload.Length is <= 0 or > 5 * 1024 * 1024)
            ModelState.AddModelError(nameof(recipeImageModel.UploadedImage), "Choose an image up to 5 MB.");
        var recipe = await _recipeService.GetAsync(recipeImageModel.Recipe.Id, ct);
        if (recipe.Id <= 0) ModelState.AddModelError("Recipe.Id", "Choose an existing recipe.");
        if (ModelState.IsValid && upload is not null)
        {
            using var input = new MemoryStream();
            await upload.CopyToAsync(input, ct);
            var data = input.ToArray();
            var extension = ImageExtension(data);
            if (extension is null) ModelState.AddModelError(nameof(recipeImageModel.UploadedImage), "Choose a PNG, JPEG, GIF or WebP image.");
            else
            {
                recipeImageModel.ImageData = data;
                recipeImageModel.Recipe = recipe;
                var fileName = Path.GetFileName((string.IsNullOrWhiteSpace(recipeImageModel.FileName) ? upload.FileName : recipeImageModel.FileName).Replace('\\', '/'));
                recipeImageModel.FileName = string.IsNullOrWhiteSpace(fileName) || fileName.Length > 50 ? Guid.NewGuid().ToString("N") + extension : fileName;
                await _recipeImageService.AddRecipeImageAsync(recipeImageModel, ct);
                return RedirectToAction(nameof(Index));
            }
        }
        ViewBag.Recipes = await _recipeService.GetAsync(ct);
        return View(recipeImageModel);
    }

    private static string? ImageExtension(byte[] bytes)
    {
        var data = bytes.AsSpan();
        if (data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return ".png";
        if (data.StartsWith(new byte[] { 255, 216, 255 })) return ".jpg";
        if (data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8)) return ".gif";
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    public IActionResult Edit(int id)
    {
        var recipeImage = _recipeImageService.GetRecipeImageById(id);
        if (recipeImage == null)
        {
            return NotFound();
        }

        return View(recipeImage);
    }

    [Authorize(Roles = AdminAccess.Role)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(int id, RecipeImageModel recipeImageModel)
    {
        if (id != recipeImageModel.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _recipeImageService.UpdateRecipeImage(recipeImageModel);
            }
            catch (InvalidOperationException)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Index));
        }

        return View(recipeImageModel);
    }

    public IActionResult Delete(int id)
    {
        var recipeImage = _recipeImageService.GetRecipeImageById(id);
        if (recipeImage == null)
        {
            return NotFound();
        }

        return View(recipeImage);
    }

    [Authorize(Roles = AdminAccess.Role)]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(int id)
    {
        _recipeImageService.DeleteRecipeImage(id);
        return RedirectToAction(nameof(Index));
    }
}


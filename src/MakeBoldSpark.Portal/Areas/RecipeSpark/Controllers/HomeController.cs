using PromptSpark.Domain.Service;
using System;
using System.Linq;
using MakeBoldSpark.Core.Models;
using WebSpark.Portal.Services.Seo;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Areas.RecipeSpark.Controllers
{
    /// <summary>
    /// Controller for Recipe management functionality
    /// </summary>
    public class HomeController : RecipeBaseController
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IRecipeService _recipeService;
        private readonly IRecipeGPTService _recipeGPTService;
        private readonly IStructuredDataService _structuredDataService;

        public HomeController(
            ILogger<HomeController> logger,
            IRecipeService recipeService,
            IRecipeGPTService recipeGPTService,
            IStructuredDataService structuredDataService)
        {
            _logger = logger;
            _recipeService = recipeService;
            _recipeGPTService = recipeGPTService;
            _structuredDataService = structuredDataService;
        }

        /// <summary>
        /// Displays the list of recipes
        /// </summary>
        public async Task<ActionResult> Index()
        {
            _logger.LogInformation("RecipeSpark Home Controller Index");
            
            ViewData["Title"] = "Recipe List - RecipeSpark";
            ViewData["Description"] = "Browse and discover recipes with ingredients, instructions, and nutritional information. Create and manage your recipe collection.";
            ViewData["Keywords"] = "recipes,recipe list,cooking,ingredients,recipe collection,meal planning";
            
            var recipes = (await _recipeService.GetAsync()).ToList();
            return View(recipes);
        }

        /// <summary>
        /// Gets recipe detail by ID
        /// </summary>
        /// <param name="id">Recipe ID</param>
        public async Task<ActionResult> Details(int id)
        {
            var recipe = await _recipeService.GetAsync(id);
            if (recipe == null)
            {
                return RedirectToAction(nameof(Index));
            }
            
            ViewData["Title"] = $"{recipe.Name} - Recipe Details";
            ViewData["Description"] = !string.IsNullOrWhiteSpace(recipe.Description) 
                ? recipe.Description 
                : $"{recipe.Name} recipe with ingredients, instructions, and serving information from RecipeSpark.";
            ViewData["Keywords"] = $"{recipe.Name},{recipe.RecipeCategoryNM ?? "recipe"},{recipe.AuthorNM},cooking,ingredients,instructions";
            
            // Add Recipe schema for SEO
            var ingredients = recipe.Ingredients?.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(i => i.Trim())
                .Where(i => !string.IsNullOrWhiteSpace(i))
                .ToList() ?? new List<string>();
                
            var instructions = recipe.Instructions?.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(i => i.Trim())
                .Where(i => !string.IsNullOrWhiteSpace(i))
                .ToList() ?? new List<string>();
            
            var recipeSchema = _structuredDataService.GetRecipeSchema(new RecipeSchemaData(
                Name: recipe.Name,
                Description: recipe.Description ?? recipe.Name,
                Image: "/dist/img/default-recipe-image.png", // TODO: Add image property to RecipeModel
                AuthorName: recipe.AuthorNM ?? "RecipeSpark Community",
                DatePublished: recipe.ModifiedDT != DateTime.MinValue ? recipe.ModifiedDT : DateTime.Now,
                PrepTime: "PT15M", // TODO: Add prep time to recipe model
                CookTime: "PT30M", // TODO: Add cook time to recipe model
                TotalTime: "PT45M",
                RecipeYield: recipe.Servings > 0 ? $"{recipe.Servings} servings" : "4 servings",
                Ingredients: ingredients,
                Instructions: instructions,
                Nutrition: null // TODO: Add nutrition info to recipe model
            ));
            
            if (recipeSchema != null)
            {
                ViewData["RecipeSchema"] = recipeSchema;
            }
            
            return View(recipe);
        }

        /// <summary>
        /// Opens AI recipe generation form
        /// </summary>
        [HttpGet]
        public async Task<ActionResult> MomCreate()
        {
            _logger.LogInformation("GET MomCreate called");
            
            ViewData["Title"] = "AI Recipe Generator - RecipeSpark";
            ViewData["Description"] = "Generate custom recipes using AI. Describe your desired dish and let AI create a complete recipe with ingredients and instructions.";
            ViewData["Keywords"] = "ai recipe,recipe generator,ai cooking,create recipe,recipe assistant";
            ViewData["NoIndex"] = true; // Tool/form page
            
            var model = new MomCreateRequestModel
            {
                RecipeCategories = (await _recipeService.GetRecipeCategoryListAsync())
                    .Select(c => new LookupModel { Value = c.Id.ToString(), Text = c.Name })
                    .ToList()
            };
            return View(model);
        }

        /// <summary>
        /// Generates a recipe using AI
        /// </summary>
        /// <param name="request">Simple request with description and category</param>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> MomCreate(MomCreateRequestModel request)
        {
            _logger.LogInformation("POST MomCreate called - Description length: {Length}, CategoryID: {CatID}",
                request?.Description?.Length ?? 0, request?.RecipeCategoryID ?? 0);

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("ModelState is INVALID");
                if (request is not null)
                {
                    // Reload categories if validation fails
                    request.RecipeCategories = (await _recipeService.GetRecipeCategoryListAsync())
                        .Select(c => new LookupModel { Value = c.Id.ToString(), Text = c.Name })
                        .ToList();
                }
                return View(request);
            }

            try
            {
                if (request is null)
                {
                    return View();
                }
                _logger.LogInformation("Generating AI recipe for category {CategoryId}", request.RecipeCategoryID);

                // Get the empty recipe model for template
                var model = await _recipeService.GetAsync(0, HttpContext.RequestAborted);

                // Get category information
                var categoryList = await _recipeService.GetRecipeCategoryListAsync(HttpContext.RequestAborted);
                var category = categoryList.FirstOrDefault(w => w.Id == request.RecipeCategoryID);

                // Generate recipe using AI
                var saveResult = await _recipeGPTService.CreateMomGPTRecipe(
                    model,
                    request.Description,
                    category?.Name ?? "Main Course", HttpContext.RequestAborted,
                    async (genRecipe, ct) =>
                    {
                        ct.ThrowIfCancellationRequested();
                        genRecipe.DomainID = 2;
                        var selected = categoryList.FirstOrDefault(w => w.Name == genRecipe.RecipeCategoryNM)
                            ?? categoryList.FirstOrDefault(w => w.Name == "Main Course");
                        if (selected != null)
                        {
                            genRecipe.RecipeCategoryID = selected.Id;
                            genRecipe.RecipeCategoryNM = selected.Name;
                            genRecipe.RecipeCategory = selected;
                        }
                        return await _recipeService.SaveAsync(genRecipe, ct);
                    });

                _logger.LogInformation("AI recipe generated successfully with ID {RecipeId}", saveResult.Id);

                // Redirect to Edit with the new Recipe ID
                return RedirectToAction("Edit", new { id = saveResult.Id });
            }
            catch (Exception ex)
            {
                if (ex is OperationCanceledException) throw;
                _logger.LogError(ex, "Error generating AI recipe");
                TempData["ErrorMessage"] = "Failed to generate recipe. Please try again.";

                if (request is not null)
                {
                    // Reload categories for retry
                    request.RecipeCategories = (await _recipeService.GetRecipeCategoryListAsync())
                        .Select(c => new LookupModel { Value = c.Id.ToString(), Text = c.Name })
                        .ToList();
                }

                return View(request);
            }
        }

        /// <summary>
        /// Opens create recipe form
        /// </summary>
        public async Task<ActionResult> Create()
        {
            var model = await _recipeService.GetAsync(0);
            return View(model);
        }

        /// <summary>
        /// Creates a new recipe
        /// </summary>
        /// <param name="recipeModel">Recipe model</param>
        [Authorize(Roles = AdminAccess.Role)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(RecipeModel recipeModel)
        {
            recipeModel.DomainID = 2; // TODO: Pull from Config

            try
            {
                var saveResult = await _recipeService.SaveAsync(recipeModel);
                TempData["SuccessMessage"] = "Recipe created successfully!";
                return RedirectToAction(nameof(Details), new { id = saveResult.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating recipe");
                TempData["ErrorMessage"] = "Failed to create recipe. Please try again.";
                return View(recipeModel);
            }
        }

        /// <summary>
        /// Opens edit recipe form
        /// </summary>
        /// <param name="id">Recipe ID</param>
        public async Task<ActionResult> Edit(int id)
        {
            var recipe = await _recipeService.GetAsync(id);
            if (recipe == null)
            {
                return RedirectToAction(nameof(Index));
            }
            return View(recipe);
        }

        /// <summary>
        /// Updates an existing recipe
        /// </summary>
        /// <param name="id">Recipe ID</param>
        /// <param name="item">Updated recipe model</param>
        [Authorize(Roles = AdminAccess.Role)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(int id, RecipeModel item)
        {
            try
            {
                var recipeToUpdate = await _recipeService.GetAsync(id);
                if (recipeToUpdate == null)
                {
                    return RedirectToAction(nameof(Index));
                }

                // Update recipe properties
                recipeToUpdate.RecipeCategoryID = item.RecipeCategoryID;
                recipeToUpdate.AuthorNM = item.AuthorNM;
                recipeToUpdate.Description = string.IsNullOrWhiteSpace(item.Description) ? " " : item.Description;
                recipeToUpdate.Name = item.Name;
                recipeToUpdate.Servings = item.Servings;
                recipeToUpdate.Ingredients = item.Ingredients;
                recipeToUpdate.Instructions = item.Instructions;

                var saveResult = await _recipeService.SaveAsync(recipeToUpdate);
                TempData["SuccessMessage"] = "Recipe updated successfully!";

                return RedirectToAction("Details", "RecipeCategory", new { id = recipeToUpdate.RecipeCategoryID });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating recipe");
                TempData["ErrorMessage"] = "Failed to update recipe. Please try again.";
                return View(item);
            }
        }

        /// <summary>
        /// Deletes a recipe
        /// </summary>
        /// <param name="id">Recipe ID</param>
        [Authorize(Roles = AdminAccess.Role)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                await _recipeService.DeleteAsync(id);
                TempData["SuccessMessage"] = "Recipe deleted successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting recipe");
                TempData["ErrorMessage"] = "Failed to delete recipe. Please try again.";
                return RedirectToAction(nameof(Index));
            }
        }
    }
}

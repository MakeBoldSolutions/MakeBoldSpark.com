using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;

namespace WebSpark.Portal.Areas.WebCMS.Controllers
{
    /// <summary>
    /// Controller for managing blog categories (distinct from recipe categories)
    /// </summary>
    [Authorize(Roles = AdminAccess.Role)]
    public class CategoryController : WebCMSBaseController
    {
        private readonly ICategoryProvider _categoryService;
        private readonly ILogger<CategoryController> _logger;
        private readonly IScopeInformation _scopeInfo;

        /// <summary>
        /// Category Controller Constructor
        /// </summary>
        public CategoryController(
            ICategoryProvider categoryService,
            ILogger<CategoryController> logger,
            IScopeInformation scopeInfo)
        {
            _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _scopeInfo = scopeInfo ?? throw new ArgumentNullException(nameof(scopeInfo));
        }

        /// <summary>
        /// Displays a list of all blog categories
        /// </summary>
        /// <returns>Index view with categories</returns>
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            try
            {
                var categories = await _categoryService.Categories();
                return View(categories);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving blog categories");
                TempData["ErrorMessage"] = "An error occurred while loading categories.";
                return View(new List<CategoryItem>());
            }
        }

        /// <summary>
        /// Displays details for a specific category
        /// </summary>
        /// <param name="id">Category ID</param>
        /// <returns>Details view for the specified category</returns>
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid category ID");
                }

                var category = await _categoryService.GetCategory(id);
                if (category == null || category.Id == 0)
                {
                    return NotFound($"Category with ID {id} was not found");
                }

                return View(category);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving category details for ID {CategoryId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading category details.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Creates a new category from a tag name
        /// </summary>
        /// <param name="tagName">Tag name to create category from</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        public async Task<IActionResult> CreateFromTag(string tagName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(tagName))
                {
                    return Json(new { success = false, message = "Category name is required." });
                }

                var category = await _categoryService.SaveCategory(tagName);
                
                if (category.Id > 0)
                {
                    return Json(new { 
                        success = true, 
                        message = "Category created successfully!", 
                        category = new { category.Id, category.Category, category.Description } 
                    });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to create category." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating category from tag: {TagName}", tagName);
                return Json(new { success = false, message = "An error occurred while creating the category." });
            }
        }

        /// <summary>
        /// Updates an existing category
        /// </summary>
        /// <param name="categoryModel">Updated category model</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(CategoryItem categoryModel)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    var success = await _categoryService.SaveCategory(categoryModel);
                    
                    if (success)
                    {
                        return Json(new { success = true, message = "Category updated successfully!" });
                    }
                    else
                    {
                        return Json(new { success = false, message = "Failed to update category." });
                    }
                }
                else
                {
                    return Json(new { success = false, message = "Please correct the validation errors." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating category with ID {CategoryId}", categoryModel.Id);
                return Json(new { success = false, message = "An error occurred while updating the category." });
            }
        }

        /// <summary>
        /// Associates a category with a post
        /// </summary>
        /// <param name="postId">Post ID</param>
        /// <param name="tagName">Category name</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        public async Task<IActionResult> AddToPost(int postId, string tagName)
        {
            try
            {
                if (postId <= 0 || string.IsNullOrWhiteSpace(tagName))
                {
                    return Json(new { success = false, message = "Invalid post ID or category name." });
                }

                var success = await _categoryService.AddPostCategory(postId, tagName);
                
                if (success)
                {
                    return Json(new { success = true, message = "Category added to post successfully!" });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to add category to post. Category may already be associated with this post." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding category {TagName} to post ID {PostId}", tagName, postId);
                return Json(new { success = false, message = "An error occurred while adding the category to the post." });
            }
        }

        /// <summary>
        /// Updates all categories for a specific post
        /// </summary>
        /// <param name="postId">Post ID</param>
        /// <param name="categories">List of categories</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        public async Task<IActionResult> UpdatePostCategories(int postId, List<CategoryItem> categories)
        {
            try
            {
                if (postId <= 0)
                {
                    return Json(new { success = false, message = "Invalid post ID." });
                }

                var success = await _categoryService.SavePostCategories(postId, categories);
                
                if (success)
                {
                    return Json(new { success = true, message = "Post categories updated successfully!" });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to update post categories." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating categories for post ID {PostId}", postId);
                return Json(new { success = false, message = "An error occurred while updating post categories." });
            }
        }

        /// <summary>
        /// Gets categories for a specific post
        /// </summary>
        /// <param name="postId">Post ID</param>
        /// <returns>JSON list of categories</returns>
        [HttpGet]
        public async Task<IActionResult> GetPostCategories(int postId)
        {
            try
            {
                if (postId <= 0)
                {
                    return Json(new List<CategoryItem>());
                }

                var categories = await _categoryService.GetPostCategories(postId);
                return Json(categories);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving categories for post ID {PostId}", postId);
                return Json(new { error = "Failed to retrieve post categories" });
            }
        }

        /// <summary>
        /// Search categories by term
        /// </summary>
        /// <param name="searchTerm">Search term</param>
        /// <returns>JSON list of matching categories</returns>
        [HttpGet]
        public async Task<IActionResult> Search(string searchTerm)
        {
            try
            {
                var categories = await _categoryService.SearchCategories(searchTerm ?? "*");
                return Json(categories);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching categories with term: {SearchTerm}", searchTerm);
                return Json(new { error = "Failed to search categories" });
            }
        }

        /// <summary>
        /// Deletes a category
        /// </summary>
        /// <param name="id">Category ID</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return Json(new { success = false, message = "Invalid category ID." });
                }

                var success = await _categoryService.RemoveCategory(id);
                
                if (success)
                {
                    return Json(new { success = true, message = "Category deleted successfully!" });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to delete category." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting category with ID {CategoryId}", id);
                return Json(new { success = false, message = "An error occurred while deleting the category." });
            }
        }

        /// <summary>
        /// Displays the category creation form
        /// </summary>
        /// <returns>Create view with empty category model</returns>
        [HttpGet]
        public IActionResult Create()
        {
            try
            {
                var category = new CategoryItem
                {
                    Category = string.Empty,
                    Description = string.Empty,
                    DateCreated = DateTime.UtcNow,
                    PostCount = 0
                };

                return View(category);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing create category form");
                TempData["ErrorMessage"] = "An error occurred while loading the category creation form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Displays the category edit form
        /// </summary>
        /// <param name="id">Category ID</param>
        /// <returns>Edit view with category model</returns>
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid category ID");
                }

                var category = await _categoryService.GetCategory(id);
                if (category == null || category.Id == 0)
                {
                    return NotFound($"Category with ID {id} was not found");
                }

                return View(category);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing edit category form for ID {CategoryId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading the category edit form.";
                return RedirectToAction(nameof(Index));
            }
        }
    }
}
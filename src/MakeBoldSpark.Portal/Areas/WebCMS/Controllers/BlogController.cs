using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;

namespace WebSpark.Portal.Areas.WebCMS.Controllers
{
    /// <summary>
    /// Controller for managing blogs and blog settings
    /// </summary>
    [Authorize(Roles = AdminAccess.Role)]
    public class BlogController : WebCMSBaseController
    {
        private readonly IBlogProvider _blogService;
        private readonly ILogger<BlogController> _logger;
        private readonly IScopeInformation _scopeInfo;

        /// <summary>
        /// Blog Controller Constructor
        /// </summary>
        public BlogController(
            IBlogProvider blogService,
            ILogger<BlogController> logger,
            IScopeInformation scopeInfo)
        {
            _blogService = blogService ?? throw new ArgumentNullException(nameof(blogService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _scopeInfo = scopeInfo ?? throw new ArgumentNullException(nameof(scopeInfo));
        }

        /// <summary>
        /// Displays a list of all blogs
        /// </summary>
        /// <returns>Index view with blogs</returns>
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Blog Management - WebCMS";
            ViewData["Description"] = "Manage blog settings, metadata, and configuration for WebCMS content.";
            ViewData["NoIndex"] = true; // Admin interface
            
            try
            {
                var blog = await _blogService.GetBlogItem();
                return View(blog);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving blog information");
                TempData["ErrorMessage"] = "An error occurred while loading blog information.";
                return View(new BlogItem());
            }
        }

        /// <summary>
        /// Displays details for the main blog
        /// </summary>
        /// <returns>Details view for the blog</returns>
        [HttpGet]
        public async Task<IActionResult> Details()
        {
            try
            {
                var blog = await _blogService.GetBlogItem();
                if (blog == null)
                {
                    return NotFound("Blog information was not found");
                }

                return View(blog);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving blog details");
                TempData["ErrorMessage"] = "An error occurred while loading blog details.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Displays the blog edit form
        /// </summary>
        /// <returns>Edit view with blog model</returns>
        [HttpGet]
        public async Task<IActionResult> Edit()
        {
            try
            {
                var blog = await _blogService.GetBlogItem();
                return View(blog);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing blog edit form");
                TempData["ErrorMessage"] = "An error occurred while loading the blog edit form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Updates the blog settings
        /// </summary>
        /// <param name="blog">Updated blog model</param>
        /// <returns>Redirect to details or edit view with errors</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BlogItem blog)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    var success = await _blogService.Update(blog);
                    
                    if (success)
                    {
                        TempData["SuccessMessage"] = "Blog settings updated successfully!";
                        return RedirectToAction(nameof(Details));
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Failed to update blog settings.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "Please correct the validation errors.";
                }

                return View(blog);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating blog settings");
                TempData["ErrorMessage"] = "An error occurred while updating blog settings.";
                return View(blog);
            }
        }

        /// <summary>
        /// Gets blog categories as JSON for API calls
        /// </summary>
        /// <returns>JSON list of categories</returns>
        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            try
            {
                var categories = await _blogService.GetBlogCategories();
                return Json(categories);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving blog categories");
                return Json(new { error = "Failed to retrieve categories" });
            }
        }
    }
}
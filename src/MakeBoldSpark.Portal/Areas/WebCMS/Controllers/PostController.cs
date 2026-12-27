using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;
using MakeBoldSpark.Core.Data;
using MakeBoldSpark.Core.Providers;
using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal.Areas.WebCMS.Controllers
{
    /// <summary>
    /// Controller for managing blog posts
    /// </summary>
    [Authorize(Roles = AdminAccess.Role)]
    public class PostController : WebCMSBaseController
    {
        private readonly IPostProvider _postService;
        private readonly ICategoryProvider _categoryService;
        private readonly IAuthorProvider _authorService;
        private readonly ILogger<PostController> _logger;
        private readonly IScopeInformation _scopeInfo;
        private readonly IStructuredDataService _structuredDataService;

        /// <summary>
        /// Post Controller Constructor
        /// </summary>
        public PostController(
            IPostProvider postService,
            ICategoryProvider categoryService,
            IAuthorProvider authorService,
            ILogger<PostController> logger,
            IScopeInformation scopeInfo,
            IStructuredDataService structuredDataService)
        {
            _postService = postService ?? throw new ArgumentNullException(nameof(postService));
            _categoryService = categoryService ?? throw new ArgumentNullException(nameof(categoryService));
            _authorService = authorService ?? throw new ArgumentNullException(nameof(authorService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _scopeInfo = scopeInfo ?? throw new ArgumentNullException(nameof(scopeInfo));
            _structuredDataService = structuredDataService ?? throw new ArgumentNullException(nameof(structuredDataService));
        }

        /// <summary>
        /// Displays a list of all posts
        /// </summary>
        /// <returns>Index view with posts</returns>
        [HttpGet]
        public async Task<IActionResult> Index(PublishedStatus filter = PublishedStatus.All)
        {
            try
            {
                var posts = await _postService.GetPosts(filter, PostType.Post);
                ViewData["Filter"] = filter;
                return View(posts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving posts");
                TempData["ErrorMessage"] = "An error occurred while loading posts.";
                return View(new List<Post>());
            }
        }

        /// <summary>
        /// Displays details for a specific post
        /// </summary>
        /// <param name="id">Post ID</param>
        /// <returns>Details view for the specified post</returns>
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid post ID");
                }

                var post = await _postService.GetPostById(id);
                if (post == null)
                {
                    return NotFound($"Post with ID {id} was not found");
                }

                // Get categories for this post
                var categories = await _categoryService.GetPostCategories(id);
                ViewData["Categories"] = categories;

                // Add Article schema for SEO
                var articleSchema = _structuredDataService.GetArticleSchema(new ArticleSchemaData(
                    Headline: post.Title,
                    Description: post.Description,
                    Image: !string.IsNullOrWhiteSpace(post.Cover) ? post.Cover : "/dist/img/default-blog-image.png",
                    DatePublished: post.Published,
                    DateModified: post.UpdatedDate,
                    AuthorName: "Make Bold Spark", // TODO: Resolve author name from post.AuthorId
                    Url: $"{Request.Scheme}://{Request.Host}/webcms/post/details/{id}"
                ));
                
                if (articleSchema != null)
                {
                    ViewData["ArticleSchema"] = articleSchema;
                }

                return View(post);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving post details for ID {PostId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading post details.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Displays the post creation form
        /// </summary>
        /// <returns>Create view with empty post model</returns>
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            try
            {
                var authors = await _authorService.GetAuthors();
                ViewData["Authors"] = authors;
                
                var categories = await _categoryService.Categories();
                ViewData["Categories"] = categories;
                
                var post = new Post
                {
                    Published = DateTime.MinValue, // Draft by default
                    PostType = PostType.Post,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow
                };

                return View(post);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing create post form");
                TempData["ErrorMessage"] = "An error occurred while loading the post creation form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Creates a new post
        /// </summary>
        /// <param name="post">New post model</param>
        /// <returns>Redirect to details or create view with errors</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Post post)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    // Generate slug from title if not provided
                    if (string.IsNullOrEmpty(post.Slug))
                    {
                        post.Slug = await _postService.GetSlugFromTitle(post.Title);
                    }

                    var success = await _postService.Add(post);
                    
                    if (success)
                    {
                        TempData["SuccessMessage"] = "Post created successfully!";
                        return RedirectToAction(nameof(Details), new { id = post.Id });
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Failed to create post. A post with this slug may already exist.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "Please correct the validation errors.";
                }

                // Reload data for the form
                var authors = await _authorService.GetAuthors();
                ViewData["Authors"] = authors;
                
                var categories = await _categoryService.Categories();
                ViewData["Categories"] = categories;

                return View(post);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating post");
                TempData["ErrorMessage"] = "An error occurred while creating the post.";
                return View(post);
            }
        }

        /// <summary>
        /// Displays the post edit form
        /// </summary>
        /// <param name="id">Post ID</param>
        /// <returns>Edit view with post model</returns>
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid post ID");
                }

                var post = await _postService.GetPostById(id);
                if (post == null)
                {
                    return NotFound($"Post with ID {id} was not found");
                }

                var authors = await _authorService.GetAuthors();
                ViewData["Authors"] = authors;
                
                var categories = await _categoryService.Categories();
                ViewData["Categories"] = categories;
                
                var postCategories = await _categoryService.GetPostCategories(id);
                ViewData["PostCategories"] = postCategories;

                return View(post);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing edit post form for ID {PostId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading the post edit form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Updates an existing post
        /// </summary>
        /// <param name="id">Post ID</param>
        /// <param name="post">Updated post model</param>
        /// <returns>Redirect to details or edit view with errors</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Post post)
        {
            try
            {
                if (id != post.Id)
                {
                    return BadRequest("Post ID mismatch");
                }

                if (ModelState.IsValid)
                {
                    var success = await _postService.Update(post);
                    
                    if (success)
                    {
                        TempData["SuccessMessage"] = "Post updated successfully!";
                        return RedirectToAction(nameof(Details), new { id });
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Failed to update post.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "Please correct the validation errors.";
                }

                // Reload data for the form
                var authors = await _authorService.GetAuthors();
                ViewData["Authors"] = authors;
                
                var categories = await _categoryService.Categories();
                ViewData["Categories"] = categories;
                
                var postCategories = await _categoryService.GetPostCategories(id);
                ViewData["PostCategories"] = postCategories;

                return View(post);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating post with ID {PostId}", id);
                TempData["ErrorMessage"] = "An error occurred while updating the post.";
                return View(post);
            }
        }

        /// <summary>
        /// Toggles the published status of a post
        /// </summary>
        /// <param name="id">Post ID</param>
        /// <param name="publish">Whether to publish or unpublish</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        public async Task<IActionResult> TogglePublish(int id, bool publish)
        {
            try
            {
                var success = await _postService.Publish(id, publish);
                
                if (success)
                {
                    return Json(new { success = true, message = publish ? "Post published successfully!" : "Post unpublished successfully!" });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to update post status." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling publish status for post ID {PostId}", id);
                return Json(new { success = false, message = "An error occurred while updating post status." });
            }
        }

        /// <summary>
        /// Toggles the featured status of a post
        /// </summary>
        /// <param name="id">Post ID</param>
        /// <param name="featured">Whether to feature or unfeature</param>
        /// <returns>JSON result</returns>
        [HttpPost]
        public async Task<IActionResult> ToggleFeatured(int id, bool featured)
        {
            try
            {
                var success = await _postService.Featured(id, featured);
                
                if (success)
                {
                    return Json(new { success = true, message = featured ? "Post featured successfully!" : "Post unfeatured successfully!" });
                }
                else
                {
                    return Json(new { success = false, message = "Failed to update post status." });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling featured status for post ID {PostId}", id);
                return Json(new { success = false, message = "An error occurred while updating post status." });
            }
        }

        /// <summary>
        /// Deletes a post
        /// </summary>
        /// <param name="id">Post ID</param>
        /// <returns>Redirect to index</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var success = await _postService.Remove(id);
                
                if (success)
                {
                    TempData["SuccessMessage"] = "Post deleted successfully!";
                }
                else
                {
                    TempData["ErrorMessage"] = "Failed to delete post.";
                }

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting post with ID {PostId}", id);
                TempData["ErrorMessage"] = "An error occurred while deleting the post.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Search posts
        /// </summary>
        /// <param name="searchTerm">Search term</param>
        /// <returns>JSON list of posts</returns>
        [HttpGet]
        public async Task<IActionResult> Search(string searchTerm)
        {
            try
            {
                if (string.IsNullOrEmpty(searchTerm))
                {
                    return Json(new List<Post>());
                }

                var posts = await _postService.SearchPosts(searchTerm);
                return Json(posts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching posts with term: {SearchTerm}", searchTerm);
                return Json(new { error = "Failed to search posts" });
            }
        }
    }
}
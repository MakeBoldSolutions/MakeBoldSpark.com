using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Data;
using MakeBoldSpark.Core.Models;
using MakeBoldSpark.Core.Providers;

namespace WebSpark.Portal.Areas.WebCMS.Controllers
{
    /// <summary>
    /// Controller for managing blog authors
    /// </summary>
    [Authorize(Roles = AdminAccess.Role)]
    public class AuthorController : WebCMSBaseController
    {
        private readonly IAuthorProvider _authorService;
        private readonly ILogger<AuthorController> _logger;
        private readonly IScopeInformation _scopeInfo;

        /// <summary>
        /// Author Controller Constructor
        /// </summary>
        public AuthorController(
            IAuthorProvider authorService,
            ILogger<AuthorController> logger,
            IScopeInformation scopeInfo)
        {
            _authorService = authorService ?? throw new ArgumentNullException(nameof(authorService));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _scopeInfo = scopeInfo ?? throw new ArgumentNullException(nameof(scopeInfo));
        }

        /// <summary>
        /// Displays a list of all authors
        /// </summary>
        /// <returns>Index view with authors</returns>
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            try
            {
                var authors = await _authorService.GetAuthors();
                return View(authors);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving authors");
                TempData["ErrorMessage"] = "An error occurred while loading authors.";
                return View(new List<Author>());
            }
        }

        /// <summary>
        /// Displays details for a specific author
        /// </summary>
        /// <param name="id">Author ID</param>
        /// <returns>Details view for the specified author</returns>
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid author ID");
                }

                var authors = await _authorService.GetAuthors();
                var author = authors.FirstOrDefault(a => a.Id == id);
                
                if (author == null)
                {
                    return NotFound($"Author with ID {id} was not found");
                }

                return View(author);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving author details for ID {AuthorId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading author details.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Displays the author creation form
        /// </summary>
        /// <returns>Create view with empty author model</returns>
        [HttpGet]
        public IActionResult Create()
        {
            try
            {
                var author = new Author
                {
                    Email = string.Empty,
                    DisplayName = string.Empty,
                    Password = string.Empty,
                    CreatedDate = DateTime.UtcNow,
                    UpdatedDate = DateTime.UtcNow,
                    IsAdmin = false
                };

                return View(author);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing create author form");
                TempData["ErrorMessage"] = "An error occurred while loading the author creation form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Creates a new author
        /// </summary>
        /// <param name="author">New author model</param>
        /// <returns>Redirect to details or create view with errors</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Author author)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    var success = await _authorService.Add(author);
                    
                    if (success)
                    {
                        TempData["SuccessMessage"] = "Author created successfully!";
                        return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Failed to create author. An author with this email may already exist.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "Please correct the validation errors.";
                }

                return View(author);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating author");
                TempData["ErrorMessage"] = "An error occurred while creating the author.";
                return View(author);
            }
        }

        /// <summary>
        /// Displays the author edit form
        /// </summary>
        /// <param name="id">Author ID</param>
        /// <returns>Edit view with author model</returns>
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid author ID");
                }

                var authors = await _authorService.GetAuthors();
                var author = authors.FirstOrDefault(a => a.Id == id);
                
                if (author == null)
                {
                    return NotFound($"Author with ID {id} was not found");
                }

                return View(author);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing edit author form for ID {AuthorId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading the author edit form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Updates an existing author
        /// </summary>
        /// <param name="id">Author ID</param>
        /// <param name="author">Updated author model</param>
        /// <returns>Redirect to details or edit view with errors</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Author author)
        {
            try
            {
                if (id != author.Id)
                {
                    return BadRequest("Author ID mismatch");
                }

                if (ModelState.IsValid)
                {
                    var success = await _authorService.Update(author);
                    
                    if (success)
                    {
                        TempData["SuccessMessage"] = "Author updated successfully!";
                        return RedirectToAction(nameof(Details), new { id });
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Failed to update author. Cannot remove the last admin user.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "Please correct the validation errors.";
                }

                return View(author);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating author with ID {AuthorId}", id);
                TempData["ErrorMessage"] = "An error occurred while updating the author.";
                return View(author);
            }
        }

        /// <summary>
        /// Displays the change password form
        /// </summary>
        /// <param name="id">Author ID</param>
        /// <returns>ChangePassword view</returns>
        [HttpGet]
        public async Task<IActionResult> ChangePassword(int id)
        {
            try
            {
                if (id <= 0)
                {
                    return BadRequest("Invalid author ID");
                }

                var authors = await _authorService.GetAuthors();
                var author = authors.FirstOrDefault(a => a.Id == id);
                
                if (author == null)
                {
                    return NotFound($"Author with ID {id} was not found");
                }

                var model = new RegisterModel
                {
                    Email = author.Email,
                    Name = author.DisplayName,
                    Password = string.Empty
                };

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error preparing change password form for author ID {AuthorId}", id);
                TempData["ErrorMessage"] = "An error occurred while loading the change password form.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Changes an author's password
        /// </summary>
        /// <param name="id">Author ID</param>
        /// <param name="model">Password change model</param>
        /// <returns>Redirect to details or change password view with errors</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(int id, RegisterModel model)
        {
            try
            {
                if (ModelState.IsValid)
                {
                    var success = await _authorService.ChangePassword(model);
                    
                    if (success)
                    {
                        TempData["SuccessMessage"] = "Password changed successfully!";
                        return RedirectToAction(nameof(Details), new { id });
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Failed to change password.";
                    }
                }
                else
                {
                    TempData["ErrorMessage"] = "Please correct the validation errors.";
                }

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error changing password for author ID {AuthorId}", id);
                TempData["ErrorMessage"] = "An error occurred while changing the password.";
                return View(model);
            }
        }

        /// <summary>
        /// Deletes an author
        /// </summary>
        /// <param name="id">Author ID</param>
        /// <returns>Redirect to index</returns>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var success = await _authorService.Remove(id);
                
                if (success)
                {
                    TempData["SuccessMessage"] = "Author deleted successfully!";
                }
                else
                {
                    TempData["ErrorMessage"] = "Failed to delete author.";
                }

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting author with ID {AuthorId}", id);
                TempData["ErrorMessage"] = "An error occurred while deleting the author.";
                return RedirectToAction(nameof(Index));
            }
        }

        /// <summary>
        /// Search authors by email
        /// </summary>
        /// <param name="email">Email to search for</param>
        /// <returns>JSON result</returns>
        [HttpGet]
        public async Task<IActionResult> FindByEmail(string email)
        {
            try
            {
                if (string.IsNullOrEmpty(email))
                {
                    return Json(new { found = false });
                }

                var author = await _authorService.FindByEmail(email);
                
                if (author != null)
                {
                    return Json(new { found = true, author = new { author.Id, author.DisplayName, author.Email, author.IsAdmin } });
                }
                else
                {
                    return Json(new { found = false });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching for author by email: {Email}", email);
                return Json(new { error = "Failed to search for author" });
            }
        }
    }
}
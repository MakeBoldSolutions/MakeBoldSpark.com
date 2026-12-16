using PromptSpark.Domain.Models;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Areas.PromptSpark.Controllers;

/// <summary>
/// Enhanced controller for managing PromptSpark exploration functionality.
/// </summary>
public class ExplorerController(
    IGPTService service,
    IUserPromptService userPromptService,
    IGPTDefinitionTypeService typeService,
    ILogger<ExplorerController> logger) : PromptSparkBaseController
{
    /// <summary>
    /// Displays the enhanced index view with search, filtering, and statistics.
    /// </summary>
    /// <returns>The enhanced index view with all sparks.</returns>
    public async Task<IActionResult> Index()
    {
        logger.LogInformation("Entering enhanced Index method.");
        
        ViewData["Title"] = "Prompt Library - PromptSpark";
        ViewData["Description"] = "Explore and discover AI prompts organized by category, output type, and functionality. Browse curated prompt definitions for various use cases.";
        ViewData["Keywords"] = "prompt library,ai prompts,prompt explorer,gpt prompts,prompt definitions,prompt catalog";
        
        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var definitionTypes = await typeService.GetAllGPTDefinitionTypes();
            stopwatch.Stop();
            
            logger.LogInformation("Retrieved {Count} GPT Definition Types in {ElapsedMs}ms.", 
                definitionTypes?.Count ?? 0, stopwatch.ElapsedMilliseconds);

            if (definitionTypes == null || !definitionTypes.Any())
            {
                logger.LogWarning("No GPT Definition Types found.");
                definitionTypes = new List<DefinitionTypeDto>();
            }

            // Add performance metrics to ViewData for potential display
            ViewData["LoadTime"] = stopwatch.ElapsedMilliseconds;
            ViewData["LastUpdated"] = DateTime.Now;

            return View(definitionTypes);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while retrieving GPT Definition Types.");
            
            // Return empty collection with error indication rather than error page
            ViewData["HasError"] = true;
            ViewData["ErrorMessage"] = "Unable to load sparks. Please try again later.";
            return View(new List<DefinitionTypeDto>());
        }
    }

    /// <summary>
    /// API endpoint for searching and filtering sparks (for AJAX requests).
    /// </summary>
    /// <param name="search">Search term</param>
    /// <param name="outputType">Output type filter</param>
    /// <param name="sortBy">Sort criteria</param>
    /// <returns>JSON result with filtered sparks</returns>
    [HttpGet]
    public async Task<IActionResult> Search(string? search = null, string? outputType = null, string? sortBy = "name")
    {
        logger.LogInformation("Search request: search='{Search}', outputType='{OutputType}', sortBy='{SortBy}'", 
            search, outputType, sortBy);
        
        try
        {
            var allSparks = await typeService.GetAllGPTDefinitionTypes();
            
            if (allSparks == null)
            {
                return Json(new { success = false, message = "No sparks available" });
            }

            // Apply search filter
            var filteredSparks = allSparks.AsEnumerable();
            
            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchTerm = search.ToLowerInvariant();
                filteredSparks = filteredSparks.Where(s => 
                    s.DefinitionType.ToLowerInvariant().Contains(searchTerm) ||
                    (s.Description?.ToLowerInvariant().Contains(searchTerm) ?? false) ||
                    s.OutputType.ToString().ToLowerInvariant().Contains(searchTerm));
            }

            // Apply output type filter
            if (!string.IsNullOrWhiteSpace(outputType) && outputType != "all")
            {
                if (Enum.TryParse<OutputType>(outputType, true, out var parsedOutputType))
                {
                    filteredSparks = filteredSparks.Where(s => s.OutputType == parsedOutputType);
                }
            }

            // Apply sorting
            filteredSparks = sortBy?.ToLowerInvariant() switch
            {
                "name" => filteredSparks.OrderBy(s => s.DefinitionType),
                "name_desc" => filteredSparks.OrderByDescending(s => s.DefinitionType),
                "updated" => filteredSparks.OrderByDescending(s => s.Updated),
                "prompts" => filteredSparks.OrderByDescending(s => s.Prompts.Count),
                "type" => filteredSparks.OrderBy(s => s.OutputType).ThenBy(s => s.DefinitionType),
                _ => filteredSparks.OrderBy(s => s.DefinitionType)
            };

            var results = filteredSparks.Take(50).Select(s => new
            {
                s.DefinitionType,
                s.Description,
                s.OutputType,
                s.Updated,
                PromptsCount = s.Prompts.Count,
                LastPrompt = s.Prompts.OrderByDescending(p => p.Created).FirstOrDefault()?.Created
            }).ToList();

            return Json(new { 
                success = true, 
                results = results,
                totalCount = results.Count,
                hasMore = allSparks.Count() > 50
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during search operation.");
            return Json(new { success = false, message = "Search failed. Please try again." });
        }
    }

    /// <summary>
    /// Retrieves chat details with enhanced error handling and performance optimization.
    /// </summary>
    /// <param name="id">User prompt ID</param>
    /// <returns>Partial view with chat details or appropriate error response</returns>
    public async Task<IActionResult> GetChatDetails(int id)
    {
        logger.LogInformation("Entering GetChatDetails method with UserPromptId: {UserPromptId}.", id);
        
        if (id <= 0)
        {
            logger.LogWarning("Invalid UserPromptId provided: {UserPromptId}.", id);
            return BadRequest("Invalid prompt ID");
        }

        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var response = await service.FindResponseByUserPromptIdAsync(id);
            stopwatch.Stop();

            if (response == null)
            {
                logger.LogWarning("No chat details found for UserPromptId: {UserPromptId}.", id);
                return NotFound($"Prompt with ID {id} not found");
            }

            logger.LogInformation("Chat details retrieved successfully for UserPromptId: {UserPromptId} in {ElapsedMs}ms.", 
                id, stopwatch.ElapsedMilliseconds);
            
            return PartialView("_UserPromptDetail", response);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while retrieving chat details for UserPromptId: {UserPromptId}.", id);
            return StatusCode(500, "Error retrieving chat details");
        }
    }

    /// <summary>
    /// Enhanced Create GET action with better model initialization.
    /// </summary>
    /// <param name="type">Optional definition type to pre-populate</param>
    /// <returns>Create view with initialized model</returns>
    [HttpGet]
    public async Task<IActionResult> Create(string? type = null)
    {
        logger.LogInformation("Entering Create (GET) method with type: {Type}.", type);
        try
        {
            var model = await userPromptService.ReadAsync(0);
            
            // Pre-populate definition type if provided
            if (!string.IsNullOrWhiteSpace(type))
            {
                model.DefinitionType = type;
                logger.LogInformation("Pre-populated DefinitionType with: {Type}.", type);
            }

            // Load available definition types for dropdown
            var availableTypes = await typeService.GetAllGPTDefinitionTypes();
            ViewBag.AvailableTypes = availableTypes?.Select(t => t.DefinitionType).ToList() ?? new List<string>();
            
            var typeCount = ((List<string>)ViewBag.AvailableTypes).Count;
            logger.LogInformation("Create model prepared successfully with {TypeCount} available types.", typeCount);
            
            return View(model);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while preparing the Create view.");
            ModelState.AddModelError("", "Unable to initialize create form. Please try again.");
            return View(new UserPromptDto { DefinitionType = type ?? "Wichita" });
        }
    }

    /// <summary>
    /// Enhanced Create POST action with better validation and error handling.
    /// </summary>
    /// <param name="model">User prompt model to create</param>
    /// <returns>Redirect to details or create view with errors</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserPromptDto model)
    {
        logger.LogInformation("Entering Create (POST) method with model: {@Model}.", new { 
            model.UserPrompt, 
            model.DefinitionType, 
            model.UserExpectedResponse 
        });

        if (!ModelState.IsValid)
        {
            logger.LogWarning("ModelState is invalid in Create (POST) method. Errors: {Errors}", 
                string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
            
            // Reload available types for dropdown
            try
            {
                var availableTypes = await typeService.GetAllGPTDefinitionTypes();
                ViewBag.AvailableTypes = availableTypes?.Select(t => t.DefinitionType).ToList() ?? new List<string>();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to reload available types for Create view.");
                ViewBag.AvailableTypes = new List<string>();
            }
            
            return View(model);
        }

        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var results = await userPromptService.CreateAsync(model);
            
            if (results != null)
            {
                logger.LogInformation("UserPrompt created successfully with UserPromptId: {UserPromptId}.", 
                    results.UserPromptId);
                
                await userPromptService.RefreshDefinitionResponses(results.UserPromptId, HttpContext.RequestAborted);
                logger.LogInformation("Response refresh completed for UserPromptId: {UserPromptId}.", results.UserPromptId);

                stopwatch.Stop();
                logger.LogInformation("UserPrompt creation completed in {ElapsedMs}ms.", stopwatch.ElapsedMilliseconds);
                
                return RedirectToAction("Details", new { id = results.DefinitionType, UserPromptId = results.UserPromptId });
            }

            logger.LogWarning("Failed to create UserPrompt. Service returned null.");
            ModelState.AddModelError("", "Failed to create prompt. Please try again.");
            
            // Reload available types
            var availableTypes = await typeService.GetAllGPTDefinitionTypes();
            ViewBag.AvailableTypes = availableTypes?.Select(t => t.DefinitionType).ToList() ?? new List<string>();
            
            return View(model);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while creating a UserPrompt.");
            ModelState.AddModelError("", "An unexpected error occurred. Please try again later.");
            
            // Reload available types
            try
            {
                var availableTypes = await typeService.GetAllGPTDefinitionTypes();
                ViewBag.AvailableTypes = availableTypes?.Select(t => t.DefinitionType).ToList() ?? new List<string>();
            }
            catch
            {
                ViewBag.AvailableTypes = new List<string>();
            }
            
            return View(model);
        }
    }

    /// <summary>
    /// Enhanced Details action with better performance and error handling.
    /// </summary>
    /// <param name="id">Definition type key</param>
    /// <param name="UserPromptId">Optional specific user prompt ID</param>
    /// <returns>Details view with spark and prompt information</returns>
    [HttpGet]
    public async Task<IActionResult> Details(string id, int UserPromptId = 0)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            logger.LogWarning("Details called with null or empty id.");
            return NotFound();
        }

        try
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            var definitionType = await typeService.GetGPTDefinitionTypeByKey(id);
            stopwatch.Stop();

            if (definitionType == null)
            {
                logger.LogWarning("DefinitionType not found for key: {Key}.", id);
                return NotFound($"Spark '{id}' not found");
            }

            // Set current user prompt ID for navigation
            definitionType.CurrentUserPromptId = UserPromptId > 0 ? UserPromptId : 0;

            // If specific prompt requested, validate it exists
            if (UserPromptId > 0)
            {
                var requestedPrompt = definitionType.Prompts.FirstOrDefault(p => p.UserPromptId == UserPromptId);
                if (requestedPrompt == null)
                {
                    logger.LogWarning("Requested UserPromptId {UserPromptId} not found for DefinitionType {DefinitionType}.", 
                        UserPromptId, id);
                    
                    // Redirect to spark overview instead of showing error
                    return RedirectToAction("Details", new { id });
                }
            }

            logger.LogInformation("Details retrieved successfully for DefinitionType: {DefinitionType}, UserPromptId: {UserPromptId} in {ElapsedMs}ms.", 
                id, UserPromptId, stopwatch.ElapsedMilliseconds);
            
            return View(definitionType);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while retrieving details for DefinitionType: {DefinitionType}, UserPromptId: {UserPromptId}.", 
                id, UserPromptId);
            
            // Return a user-friendly error view instead of generic error
            ViewBag.ErrorMessage = "Unable to load spark details. Please try again later.";
            ViewBag.SparkName = id;
            return View("SparkError");
        }
    }

    /// <summary>
    /// API endpoint to get spark statistics for dashboard.
    /// </summary>
    /// <returns>JSON with spark statistics</returns>
    [HttpGet]
    public async Task<IActionResult> GetStats()
    {
        try
        {
            var sparks = await typeService.GetAllGPTDefinitionTypes();
            
            if (sparks == null)
            {
                return Json(new { success = false });
            }

            var stats = new
            {
                totalSparks = sparks.Count(),
                totalPrompts = sparks.Sum(s => s.Prompts.Count),
                outputTypes = sparks.Select(s => s.OutputType).Distinct().Count(),
                recentlyUpdated = sparks.Count(s => s.Updated >= DateTime.Now.AddDays(-7)),
                mostActive = sparks.OrderByDescending(s => s.Prompts.Count)
                    .Take(3)
                    .Select(s => new { s.DefinitionType, PromptsCount = s.Prompts.Count })
                    .ToList(),
                outputTypeBreakdown = sparks.GroupBy(s => s.OutputType)
                    .Select(g => new { OutputType = g.Key.ToString(), Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .ToList()
            };

            return Json(new { success = true, stats });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error retrieving spark statistics.");
            return Json(new { success = false, message = "Unable to load statistics" });
        }
    }

    /// <summary>
    /// Test endpoint to check PromptSpark database seeding status
    /// </summary>
    /// <returns>JSON with seeding status and counts</returns>
    [HttpGet]
    public async Task<IActionResult> TestSeeding()
    {
        try
        {
            var definitionTypesCount = await typeService.GetAllGPTDefinitionTypes();
            
            var result = new
            {
                success = true,
                seedingStatus = "Data available",
                totalDefinitionTypes = definitionTypesCount?.Count() ?? 0,
                totalPrompts = definitionTypesCount?.Sum(dt => dt.Prompts.Count) ?? 0,
                totalDefinitions = definitionTypesCount?.Sum(dt => dt.Definitions.Count) ?? 0,
                sampleTypes = definitionTypesCount?.Take(5).Select(dt => new { 
                    dt.DefinitionType, 
                    dt.Description,
                    OutputType = dt.OutputType.ToString(),
                    PromptsCount = dt.Prompts.Count,
                    DefinitionsCount = dt.Definitions.Count
                }).ToArray() ?? Array.Empty<object>(),
                message = definitionTypesCount?.Any() == true 
                    ? "Database contains seeded data" 
                    : "Database appears to be empty - seeding may be needed"
            };

            return Json(result);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error checking seeding status.");
            return Json(new { 
                success = false, 
                seedingStatus = "Error",
                message = ex.Message 
            });
        }
    }
}

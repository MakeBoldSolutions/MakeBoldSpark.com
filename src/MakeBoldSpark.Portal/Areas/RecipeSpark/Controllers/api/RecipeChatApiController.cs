using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.ComponentModel.DataAnnotations;
using WebSpark.Portal.Areas.RecipeSpark.Models;
using WebSpark.Portal.Areas.RecipeSpark.Services;
using WebSpark.Portal.Filters;

namespace WebSpark.Portal.Areas.RecipeSpark.Controllers.api;

/// <summary>
/// API controller for Recipe Chat functionality with structured logging and metrics
/// </summary>
[Area("RecipeSpark")]
[Route("api/integrations/recipespark/v1/chat")]
[Route("api/v1/recipespark/chat")]
[ApiController]
[Produces("application/json")]
[ServiceFilter(typeof(ApiRequestLoggingFilter))]
public class RecipeChatApiController : ControllerBase
{
    private readonly WebSpark.Portal.Areas.RecipeSpark.Services.IChatService _chatService;
    private readonly HintGenerationService _hintService;
    private readonly ILogger<RecipeChatApiController> _logger;

    public RecipeChatApiController(
        WebSpark.Portal.Areas.RecipeSpark.Services.IChatService chatService,
        HintGenerationService hintService,
        ILogger<RecipeChatApiController> logger)
    {
        _chatService = chatService;
        _hintService = hintService;
        _logger = logger;
    }

    /// <summary>
    /// Creates a new chat session for a recipe
    /// </summary>
    /// <param name="request">Session creation request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Created chat session</returns>
    [HttpPost("sessions")]
    [EnableRateLimiting("RecipeChatSessionPolicy")]
    [ProducesResponseType(typeof(ApiResponse<ChatSessionModel>), 201)]
    [ProducesResponseType(typeof(ApiErrorResponse), 400)]
    [ProducesResponseType(typeof(ApiErrorResponse), 401)]
    [ProducesResponseType(typeof(ApiErrorResponse), 429)]
    public async Task<ActionResult<ApiResponse<ChatSessionModel>>> CreateSession(
        [FromBody] CreateSessionRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new ApiErrorResponse
                {
                    Message = "Validation failed",
                    ValidationErrors = ModelState.ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToList() ?? new List<string>())
                });
            }

            var session = await _chatService.CreateSessionAsync(request.RecipeId, cancellationToken);

            _logger.LogInformation("Created chat session {SessionId} for recipe {RecipeId} from {IpAddress}",
                session.SessionId, request.RecipeId, GetClientIpAddress());

            return Created($"/api/v1/recipespark/chat/sessions/{session.SessionId}", new ApiResponse<ChatSessionModel>
            {
                Data = session,
                Success = true,
                Message = "Session created successfully"
            });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("not found"))
        {
            _logger.LogWarning("Recipe {RecipeId} not found", request.RecipeId);
            return BadRequest(new ApiErrorResponse
            {
                Message = "Recipe not found",
                Details = ex.Message,
                ValidationErrors = new Dictionary<string, List<string>>
                {
                    ["recipeId"] = new List<string> { "Recipe must exist" }
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating session for recipe {RecipeId}", request.RecipeId);
            return StatusCode(500, new ApiErrorResponse
            {
                Message = "An error occurred while creating the session",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Sends a message in a chat session and receives LLM response
    /// </summary>
    /// <param name="id">Session ID</param>
    /// <param name="request">Message request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Assistant's response message</returns>
    [HttpPost("sessions/{id}/messages")]
    [EnableRateLimiting("RecipeChatMessagePolicy")]
    [ProducesResponseType(typeof(ApiResponse<ChatMessageModel>), 200)]
    [ProducesResponseType(typeof(ApiErrorResponse), 400)]
    [ProducesResponseType(typeof(ApiErrorResponse), 401)]
    [ProducesResponseType(typeof(ApiErrorResponse), 404)]
    [ProducesResponseType(typeof(ApiErrorResponse), 410)]
    [ProducesResponseType(typeof(ApiErrorResponse), 429)]
    [ProducesResponseType(typeof(ApiErrorResponse), 503)]
    public async Task<ActionResult<ApiResponse<ChatMessageModel>>> SendMessage(
        string id,
        [FromBody] SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new ApiErrorResponse
                {
                    Message = "Validation failed",
                    ValidationErrors = ModelState.ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToList() ?? new List<string>())
                });
            }

            var message = await _chatService.SendMessageAsync(id, request.SessionToken, request.Message, cancellationToken);

            _logger.LogInformation("Sent message in session {SessionId}, role: {Role}",
                id, message.Role);

            return Ok(new ApiResponse<ChatMessageModel>
            {
                Data = message,
                Success = true,
                Message = "Message sent successfully"
            });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Unauthorized access to session {SessionId}", id);
            return Unauthorized(new ApiErrorResponse
            {
                Message = "Unauthorized",
                Details = ex.Message
            });
        }
        catch (InvalidOperationException ex) when (ex.Message == "SESSION_NOT_FOUND")
        {
            _logger.LogWarning("Session {SessionId} not found or deleted", id);
            return NotFound(new ApiErrorResponse
            {
                Message = "Session not found",
                Details = $"Session {id} does not exist or has been deleted"
            });
        }
        catch (InvalidOperationException ex) when (ex.Message == "SESSION_EXPIRED")
        {
            _logger.LogWarning("Session {SessionId} expired", id);
            return StatusCode(410, new ApiErrorResponse
            {
                Message = "Session expired",
                Details = "This session has expired. Please create a new session."
            });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("LLM"))
        {
            _logger.LogError(ex, "LLM service error for session {SessionId}", id);
            return StatusCode(503, new ApiErrorResponse
            {
                Message = "LLM service temporarily unavailable",
                Details = "The AI service is temporarily unavailable. Please try again in a moment."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending message in session {SessionId}", id);
            return StatusCode(500, new ApiErrorResponse
            {
                Message = "An error occurred while processing your message",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Retrieves a chat session with message history
    /// </summary>
    /// <param name="id">Session ID</param>
    /// <param name="sessionToken">Session token for ownership validation</param>
    /// <param name="pageNumber">Page number (default 1)</param>
    /// <param name="pageSize">Page size (default 50, max 100)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Chat session with messages</returns>
    [HttpGet("sessions/{id}")]
    [EnableRateLimiting("RecipeChatHistoryPolicy")]
    [ProducesResponseType(typeof(ApiResponse<ChatSessionModel>), 200)]
    [ProducesResponseType(typeof(ApiErrorResponse), 400)]
    [ProducesResponseType(typeof(ApiErrorResponse), 404)]
    [ProducesResponseType(typeof(ApiErrorResponse), 410)]
    [ProducesResponseType(typeof(ApiErrorResponse), 429)]
    public async Task<ActionResult<ApiResponse<ChatSessionModel>>> GetSession(
        string id,
        [FromQuery, Required] string sessionToken,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sessionToken))
            {
                return BadRequest(new ApiErrorResponse
                {
                    Message = "Session token is required",
                    ValidationErrors = new Dictionary<string, List<string>>
                    {
                        ["sessionToken"] = new List<string> { "sessionToken query parameter is required" }
                    }
                });
            }

            if (pageSize > 100)
            {
                pageSize = 100;
            }

            var session = await _chatService.GetSessionAsync(id, sessionToken, pageNumber, pageSize, cancellationToken);

            if (session == null)
            {
                _logger.LogWarning("Session {SessionId} not found or expired", id);
                return StatusCode(410, new ApiErrorResponse
                {
                    Message = "Session not found or expired",
                    Details = $"Session {id} does not exist or has expired"
                });
            }

            return Ok(new ApiResponse<ChatSessionModel>
            {
                Data = session,
                Success = true,
                Message = "Session retrieved successfully",
                Pagination = new PaginationMetadata
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalPages = (int)Math.Ceiling(session.MessageCount / (double)pageSize),
                    TotalRecords = session.MessageCount
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving session {SessionId}", id);
            return StatusCode(500, new ApiErrorResponse
            {
                Message = "An error occurred while retrieving the session",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Deletes a chat session (soft delete)
    /// </summary>
    /// <param name="id">Session ID</param>
    /// <param name="sessionToken">Session token for ownership validation</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Success status</returns>
    [HttpDelete("sessions/{id}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(typeof(ApiErrorResponse), 400)]
    [ProducesResponseType(typeof(ApiErrorResponse), 404)]
    public async Task<IActionResult> DeleteSession(
        string id,
        [FromQuery, Required] string sessionToken,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(sessionToken))
            {
                return BadRequest(new ApiErrorResponse
                {
                    Message = "Session token is required",
                    ValidationErrors = new Dictionary<string, List<string>>
                    {
                        ["sessionToken"] = new List<string> { "sessionToken query parameter is required" }
                    }
                });
            }

            var deleted = await _chatService.DeleteSessionAsync(id, sessionToken, cancellationToken);

            if (!deleted)
            {
                _logger.LogWarning("Session {SessionId} not found for deletion", id);
                return NotFound(new ApiErrorResponse
                {
                    Message = "Session not found",
                    Details = $"Session {id} does not exist"
                });
            }

            _logger.LogInformation("Deleted session {SessionId}", id);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting session {SessionId}", id);
            return StatusCode(500, new ApiErrorResponse
            {
                Message = "An error occurred while deleting the session",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Submits a rating for a message
    /// </summary>
    /// <param name="id">Session ID</param>
    /// <param name="messageId">Message ID</param>
    /// <param name="request">Rating request</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Created rating</returns>
    [HttpPost("sessions/{id}/messages/{messageId}/rating")]
    [ProducesResponseType(typeof(ApiResponse<MessageRatingModel>), 201)]
    [ProducesResponseType(typeof(ApiErrorResponse), 400)]
    [ProducesResponseType(typeof(ApiErrorResponse), 401)]
    [ProducesResponseType(typeof(ApiErrorResponse), 409)]
    public async Task<ActionResult<ApiResponse<MessageRatingModel>>> RateMessage(
        string id,
        string messageId,
        [FromBody] RateMessageRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new ApiErrorResponse
                {
                    Message = "Validation failed",
                    ValidationErrors = ModelState.ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value?.Errors.Select(e => e.ErrorMessage).ToList() ?? new List<string>())
                });
            }

            var ipAddress = GetClientIpAddress();
            var rating = await _chatService.RateMessageAsync(
                id, messageId, request.SessionToken, request.Rating, request.FeedbackText, ipAddress, cancellationToken);

            _logger.LogInformation("Rated message {MessageId} with {Rating} from {IpAddress}",
                messageId, request.Rating, ipAddress);

            return Created($"/api/v1/recipespark/chat/sessions/{id}/messages/{messageId}/rating", new ApiResponse<MessageRatingModel>
            {
                Data = rating,
                Success = true,
                Message = "Rating submitted successfully"
            });
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("Unauthorized access to session {SessionId}", id);
            return Unauthorized(new ApiErrorResponse
            {
                Message = "Unauthorized",
                Details = ex.Message
            });
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already rated"))
        {
            _logger.LogWarning("Duplicate rating attempt for message {MessageId} from {IpAddress}",
                messageId, GetClientIpAddress());
            return Conflict(new ApiErrorResponse
            {
                Message = "You have already rated this message",
                Details = "Only one rating per message is allowed from the same IP address"
            });
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning("Invalid operation for message rating: {Message}", ex.Message);
            return BadRequest(new ApiErrorResponse
            {
                Message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rating message {MessageId}", messageId);
            return StatusCode(500, new ApiErrorResponse
            {
                Message = "An error occurred while submitting your rating",
                Details = ex.Message
            });
        }
    }

    /// <summary>
    /// Gets contextual chat hints for a recipe
    /// </summary>
    /// <param name="recipeId">Recipe ID</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of chat hints</returns>
    [HttpGet("~/api/v1/recipespark/recipes/{recipeId}/chat/hints")]
    [HttpGet("~/api/integrations/recipespark/v1/recipes/{recipeId}/chat/hints")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(ApiResponse<List<ChatHintModel>>), 200)]
    [ProducesResponseType(typeof(ApiErrorResponse), 400)]
    public async Task<ActionResult<ApiResponse<List<ChatHintModel>>>> GetHints(
        int recipeId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (recipeId <= 0)
            {
                return BadRequest(new ApiErrorResponse
                {
                    Message = "Invalid recipe ID",
                    ValidationErrors = new Dictionary<string, List<string>>
                    {
                        ["recipeId"] = new List<string> { "Recipe ID must be greater than 0" }
                    }
                });
            }

            var hints = await _hintService.GetHintsForRecipeAsync(recipeId, cancellationToken);

            // Generate ETag based on hint count and recipe ID for cache validation
            var eTag = $"\"{recipeId}-{hints.Count}-{hints.FirstOrDefault()?.HintId ?? 0}\"";
            Response.Headers.Append("ETag", eTag);

            // Check If-None-Match header for conditional requests
            if (Request.Headers.TryGetValue("If-None-Match", out var clientETag) && clientETag == eTag)
            {
                return StatusCode(304); // Not Modified
            }

            return Ok(new ApiResponse<List<ChatHintModel>>
            {
                Data = hints,
                Success = true,
                Message = $"Retrieved {hints.Count} hints"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting hints for recipe {RecipeId}", recipeId);
            return StatusCode(500, new ApiErrorResponse
            {
                Message = "An error occurred while retrieving hints",
                Details = ex.Message
            });
        }
    }

    // Request Models

    /// <summary>
    /// Request to create a new chat session
    /// </summary>
    public class CreateSessionRequest
    {
        /// <summary>
        /// The recipe ID to create a chat session for
        /// </summary>
        [Required(ErrorMessage = "Recipe ID is required")]
        [Range(1, int.MaxValue, ErrorMessage = "Recipe ID must be greater than 0")]
        public int RecipeId { get; set; }
    }

    /// <summary>
    /// Request to send a message in a chat session
    /// </summary>
    public class SendMessageRequest
    {
        /// <summary>
        /// The user's message
        /// </summary>
        [Required(ErrorMessage = "Message is required")]
        [StringLength(500, MinimumLength = 1, ErrorMessage = "Message must be between 1 and 500 characters")]
        public string Message { get; set; } = null!;

        /// <summary>
        /// Session token for ownership validation
        /// </summary>
        [Required(ErrorMessage = "Session token is required")]
        public string SessionToken { get; set; } = null!;
    }

    /// <summary>
    /// Request to rate a message
    /// </summary>
    public class RateMessageRequest
    {
        /// <summary>
        /// Rating value: 1 (thumbs up) or -1 (thumbs down)
        /// </summary>
        [Required(ErrorMessage = "Rating is required")]
        [Range(-1, 1, ErrorMessage = "Rating must be either 1 (thumbs up) or -1 (thumbs down)")]
        public int Rating { get; set; }

        /// <summary>
        /// Optional feedback text
        /// </summary>
        [MaxLength(1000, ErrorMessage = "Feedback text cannot exceed 1000 characters")]
        public string? FeedbackText { get; set; }

        /// <summary>
        /// Session token for ownership validation
        /// </summary>
        [Required(ErrorMessage = "Session token is required")]
        public string SessionToken { get; set; } = null!;
    }

    // Helper Methods

    private string GetClientIpAddress()
    {
        var forwardedFor = Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            return forwardedFor.Split(',')[0].Trim();
        }

        return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

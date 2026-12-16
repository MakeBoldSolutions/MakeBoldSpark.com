using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PromptSpark.Domain.Service;
using PromptSpark.Domain.Models.OpenAI;
using WebSpark.Portal.Areas.RecipeSpark.Data;

namespace WebSpark.Portal.Controllers;

/// <summary>
/// Health check endpoints for monitoring API availability
/// </summary>
[ApiController]
[Route("api/admin/webspark/health")]
[Produces("application/json")]
public class HealthController : ControllerBase
{
    private readonly ILogger<HealthController> _logger;
    private readonly RecipeChatContext _chatContext;
    private readonly IModelProfileResolver _modelResolver;

    public HealthController(
        ILogger<HealthController> logger,
        RecipeChatContext chatContext,
        IModelProfileResolver modelResolver)
    {
        _logger = logger;
        _chatContext = chatContext;
        _modelResolver = modelResolver;
    }

    /// <summary>
    /// Basic health check - returns 200 if API is running
    /// </summary>
    /// <returns>HTTP 200 OK with basic status</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        return Ok(new
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            Service = "WebSpark.Portal",
            Version = "1.0.0"
        });
    }

    /// <summary>
    /// Readiness health check - verifies database and LLM service accessibility
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>HTTP 200 OK if all dependencies ready, 503 Service Unavailable if not</returns>
    [HttpGet("ready")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetReady(CancellationToken cancellationToken = default)
    {
        var checks = new Dictionary<string, HealthCheckResult>();
        var overallHealthy = true;

        // Check database connectivity
        try
        {
            if (!await _chatContext.Database.CanConnectAsync(cancellationToken))
                throw new InvalidOperationException("Database unavailable.");
            checks["database"] = new HealthCheckResult
            {
                Status = "Healthy",
                Description = "RecipeChatContext connection successful"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database health check failed");
            checks["database"] = new HealthCheckResult
            {
                Status = "Unhealthy",
                Description = "Database connection failed",
                Error = "Dependency unavailable"
            };
            overallHealthy = false;
        }

        // Check LLM service availability
        try
        {
            // Simple ping to verify service is registered and accessible
            // Don't make actual API call to avoid costs
            foreach (var profile in ModelProfiles.All) _modelResolver.Resolve(profile);

            checks["llm_service"] = new HealthCheckResult
            {
                Status = "Healthy",
                Description = "Model profiles valid; provider access requires staging evaluation"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "LLM service health check failed");
            checks["llm_service"] = new HealthCheckResult
            {
                Status = "Unhealthy",
                Description = "LLM service unavailable",
                Error = "Model configuration invalid"
            };
            overallHealthy = false;
        }

        var response = new
        {
            Status = overallHealthy ? "Healthy" : "Unhealthy",
            Timestamp = DateTime.UtcNow,
            Checks = checks
        };

        if (!overallHealthy)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, response);
        }

        return Ok(response);
    }
}

/// <summary>
/// Health check result for individual service
/// </summary>
public class HealthCheckResult
{
    public string Status { get; set; } = "Unknown";
    public string Description { get; set; } = string.Empty;
    public string? Error { get; set; }
}

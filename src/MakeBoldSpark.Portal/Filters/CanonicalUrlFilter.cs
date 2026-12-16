using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal.Filters;

/// <summary>
/// Action filter that sets canonical URL and robots directives consistently across all MVC actions.
/// Prevents duplicate content issues by normalizing URLs and filtering query parameters.
/// </summary>
public class CanonicalUrlFilter : IActionFilter
{
    private readonly ICanonicalUrlHelper _canonicalUrlHelper;
    private readonly ILogger<CanonicalUrlFilter> _logger;

    public CanonicalUrlFilter(ICanonicalUrlHelper canonicalUrlHelper, ILogger<CanonicalUrlFilter> logger)
    {
        _canonicalUrlHelper = canonicalUrlHelper;
        _logger = logger;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        // No action needed before execution
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
        // Only process HTML responses
        if (context.Result is ViewResult || context.Result is PartialViewResult)
        {
            try
            {
                var httpContext = context.HttpContext;
                var canonicalUrl = _canonicalUrlHelper.GetCanonicalUrl(httpContext);
                
                // Set ViewData so the _metatags.cshtml partial can use it
                if (context.Controller is Controller controller)
                {
                    controller.ViewData["CanonicalUrl"] = canonicalUrl;
                    
                    // Set robots directive if not already set
                    if (!controller.ViewData.ContainsKey("NoIndex"))
                    {
                        // Check if this is an admin or diagnostic route
                        var path = httpContext.Request.Path.Value?.ToLowerInvariant() ?? "";
                        var noIndex = path.StartsWith("/admin") || 
                                     path.StartsWith("/identity") || 
                                     path.StartsWith("/api/diagnostics") ||
                                     path.StartsWith("/error");
                        
                        if (noIndex)
                        {
                            controller.ViewData["NoIndex"] = true;
                        }
                    }
                }
                
                // Add Link header for canonical URL (in addition to meta tag)
                httpContext.Response.Headers.Append("Link", $"<{canonicalUrl}>; rel=\"canonical\"");
                
                _logger.LogDebug("Set canonical URL for {Path}: {CanonicalUrl}", 
                    httpContext.Request.Path, canonicalUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to set canonical URL in filter");
            }
        }
    }
}

using Microsoft.Extensions.Options;
using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal.Middleware;

/// <summary>
/// Middleware that enforces URL normalization (trailing slash removal and lowercase URLs).
/// Redirects non-canonical URLs to their canonical form to prevent duplicate content.
/// </summary>
public class UrlNormalizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly SeoOptions _seoOptions;
    private readonly ILogger<UrlNormalizationMiddleware> _logger;

    public UrlNormalizationMiddleware(
        RequestDelegate next,
        IOptions<SeoOptions> seoOptions,
        ILogger<UrlNormalizationMiddleware> logger)
    {
        _next = next;
        _seoOptions = seoOptions.Value;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var path = request.Path.Value ?? "/";

        // A 301 can turn a POST into a GET and discard its form body.
        // Canonical redirects only apply to requests that read a page.
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            await _next(context);
            return;
        }
        
        // Skip normalization for:
        // - Static files (have extension)
        // - API endpoints
        // - SignalR hubs
        // - Already normalized paths
        if (ShouldSkipNormalization(path))
        {
            await _next(context);
            return;
        }

        var normalizedPath = path;
        var needsRedirect = false;

        // Remove trailing slash (except root)
        if (_seoOptions.RemoveTrailingSlash && 
            path.Length > 1 && 
            path.EndsWith('/') && 
            !path.EndsWith("//"))
        {
            normalizedPath = path.TrimEnd('/');
            needsRedirect = true;
        }

        // Enforce lowercase URLs
        if (_seoOptions.EnforceLowercaseUrls && path != path.ToLowerInvariant())
        {
            normalizedPath = normalizedPath.ToLowerInvariant();
            needsRedirect = true;
        }

        if (needsRedirect)
        {
            var queryString = request.QueryString.HasValue ? request.QueryString.Value : "";
            var redirectUrl = normalizedPath + queryString;
            
            _logger.LogDebug("Redirecting {Original} to {Normalized}", path, redirectUrl);
            
            // Use 301 Permanent Redirect for SEO
            context.Response.Redirect(redirectUrl, permanent: true);
            return;
        }

        await _next(context);
    }

    private bool ShouldSkipNormalization(string path)
    {
        // Skip if path has file extension (static files)
        if (path.Contains('.') && !path.EndsWith('/'))
        {
            var extension = Path.GetExtension(path);
            if (!string.IsNullOrEmpty(extension))
                return true;
        }

        // Skip API endpoints
        if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return true;

        // Skip SignalR hubs
        if (path.EndsWith("hub", StringComparison.OrdinalIgnoreCase) || 
            path.Contains("hub/", StringComparison.OrdinalIgnoreCase))
            return true;

        // Skip health checks and diagnostics
        if (path.StartsWith("/health", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/_", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }
}

/// <summary>
/// Extension methods for registering URL normalization middleware
/// </summary>
public static class UrlNormalizationMiddlewareExtensions
{
    public static IApplicationBuilder UseUrlNormalization(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<UrlNormalizationMiddleware>();
    }
}

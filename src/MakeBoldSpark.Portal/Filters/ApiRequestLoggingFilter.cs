using Microsoft.AspNetCore.Mvc.Filters;
using System.Diagnostics;

namespace WebSpark.Portal.Filters;

/// <summary>
/// Action filter for structured logging of API requests with metrics
/// Logs: timestamp, endpoint, keyId, sessionId, response time, status code
/// </summary>
public class ApiRequestLoggingFilter : IAsyncActionFilter
{
    private readonly ILogger<ApiRequestLoggingFilter> _logger;

    public ApiRequestLoggingFilter(ILogger<ApiRequestLoggingFilter> logger)
    {
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var stopwatch = Stopwatch.StartNew();
        var startTime = DateTime.UtcNow;
        var requestPath = context.HttpContext.Request.Path;
        var requestMethod = context.HttpContext.Request.Method;

        // Extract API Key ID if available
        var apiKeyId = context.HttpContext.Items["ApiKeyId"]?.ToString() ?? "unknown";

        // Extract session ID from route data if available
        var sessionId = context.RouteData.Values.ContainsKey("id") 
            ? context.RouteData.Values["id"]?.ToString() 
            : null;

        // Extract client IP address
        var ipAddress = GetClientIpAddress(context.HttpContext);

        // Log request start
        _logger.LogInformation(
            "[API Request Start] {Timestamp} | {Method} {Path} | KeyId: {ApiKeyId} | SessionId: {SessionId} | IP: {IpAddress}",
            startTime,
            requestMethod,
            requestPath,
            apiKeyId,
            sessionId ?? "N/A",
            ipAddress);

        // Execute the action
        var resultContext = await next();

        stopwatch.Stop();
        var statusCode = resultContext.HttpContext.Response.StatusCode;
        var responseTime = stopwatch.ElapsedMilliseconds;

        // Determine log level based on status code
        var logLevel = statusCode >= 500 ? LogLevel.Error :
                       statusCode >= 400 ? LogLevel.Warning :
                       LogLevel.Information;

        // Log request completion with structured data
        _logger.Log(logLevel,
            "[API Request Complete] {Timestamp} | {Method} {Path} | Status: {StatusCode} | Duration: {ResponseTimeMs}ms | KeyId: {ApiKeyId} | SessionId: {SessionId} | IP: {IpAddress}",
            DateTime.UtcNow,
            requestMethod,
            requestPath,
            statusCode,
            responseTime,
            apiKeyId,
            sessionId ?? "N/A",
            ipAddress);

        // Log slow requests (> 3 seconds)
        if (responseTime > 3000)
        {
            _logger.LogWarning(
                "[Slow Request] {Method} {Path} took {ResponseTimeMs}ms | KeyId: {ApiKeyId} | SessionId: {SessionId}",
                requestMethod,
                requestPath,
                responseTime,
                apiKeyId,
                sessionId ?? "N/A");
        }

        // Add custom response headers for observability
        resultContext.HttpContext.Response.Headers.TryAdd("X-Response-Time-Ms", responseTime.ToString());
        resultContext.HttpContext.Response.Headers.TryAdd("X-Request-Id", context.HttpContext.TraceIdentifier);
    }

    private static string GetClientIpAddress(HttpContext context)
    {
        // Check X-Forwarded-For header (Azure App Service, proxies)
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            // Take the first IP if multiple are present
            return forwardedFor.Split(',')[0].Trim();
        }

        // Fall back to RemoteIpAddress
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

using System.Diagnostics;
using MakeBoldSpark.Api.Features.ArrowSparkReactions;
using MakeBoldSpark.Api.Features.Members;
using System.Security.Claims;

namespace MakeBoldSpark.Api.Infrastructure.Observability;

public class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    // Logs request metadata only; never log request or response bodies here.

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();

        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault()
                            ?? context.TraceIdentifier;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Correlation-ID"] = correlationId;
            return Task.CompletedTask;
        });

        await next(context);

        // ArrowSpark reactions are not logged per request (API-94); failures are logged by the endpoint filter.
        if (ArrowSparkReactionEndpoints.IsReactionRoute(context.Request.Path)) return;

        sw.Stop();

        var path = context.Request.Path.Value ?? "/";
        var segments = path.TrimStart('/').Split('/');
        var featureName = segments.Length > 1 ? segments[1] : segments.FirstOrDefault() ?? "unknown";
        var operationName = context.GetEndpoint()?.DisplayName ?? path;
        var statusCode = context.Response.StatusCode;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var success = statusCode < 400;

        // Who opened which record is private on member routes (ADR 0020, ADR 0022), so log the route's pattern and no member.
        if (MemberApp.For(context.Request.Path) is { } app)
        {
            path = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? app.MemberRoute;
            operationName = context.GetEndpoint()?.DisplayName ?? path;
            userId = "not logged";
        }

        // Not {RequestPath}: the log of the server would put the full address there, from the field that ASP.NET gives every entry.
        logger.LogInformation(
            "HTTP {Method} {Path} responded {StatusCode} in {DurationMs}ms | CorrelationId={CorrelationId} | UserId={UserId} | Feature={FeatureName} | Operation={OperationName} | Success={Success}",
            context.Request.Method,
            path,
            statusCode,
            sw.ElapsedMilliseconds,
            correlationId,
            userId ?? "anonymous",
            featureName,
            operationName,
            success);
    }
}

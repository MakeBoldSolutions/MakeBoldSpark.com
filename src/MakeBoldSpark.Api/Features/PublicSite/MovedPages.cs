namespace MakeBoldSpark.Api.Features.PublicSite;

/// <summary>Sends old public page addresses to the page, or the project site, that replaced them.</summary>
public static class MovedPages
{
    private const string Articles = "/insights/";

    private static readonly Dictionary<string, string> Moved = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/ecosystem.html"] = "/",
        ["/vision.html"] = "/about/",
        ["/systems"] = "/",
        ["/systems/devspark"] = "https://dev.makeboldspark.com/",
        ["/systems/apitestspark"] = "https://demo.makeboldspark.com/api-test-spark/host-api",
        ["/systems/webspark"] = "https://demo.makeboldspark.com/",
        ["/systems/makeboldspark"] = "/about/",
        ["/insights/devspark"] = Articles,
        ["/insights/apitestspark"] = Articles,
        ["/insights/webspark"] = Articles,
        ["/insights/makeboldspark"] = Articles,
        ["/GitHubSpark"] = "https://github-stats.makeboldspark.com/"
    };

    /// <summary>Must run before static files, which would otherwise answer first.</summary>
    public static IApplicationBuilder UseMovedPages(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var path = context.Request.Path.Value ?? "";
        if (path.EndsWith("/index.html", StringComparison.OrdinalIgnoreCase)) path = path[..^"index.html".Length];
        if ((HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method)) &&
            Moved.TryGetValue(path.TrimEnd('/'), out var target))
        {
            context.Response.Redirect(target, permanent: true);
            return Task.CompletedTask;
        }
        return next(context);
    });
}

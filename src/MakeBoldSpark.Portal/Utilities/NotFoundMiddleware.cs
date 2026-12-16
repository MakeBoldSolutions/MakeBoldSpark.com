namespace WebSpark.Portal.Utilities;

public class NotFoundMiddleware(RequestDelegate next, ILogger<NotFoundMiddleware> _logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        await next(context);

        // Handle both 404 Not Found and 405 Method Not Allowed
        if (context.Response.StatusCode == 404 || context.Response.StatusCode == 405)
        {
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = 200; // Reset status code to avoid loop
            }
            else
            {
                _logger.LogWarning("Response has already started, cannot reset status code for {StatusCode}", context.Response.StatusCode);
                return;
            }

            var requestPath = context.Request.Path.ToString().ToLower();
            var originalStatusCode = context.Response.StatusCode == 404 ? 404 : 405;

            if (IsRedirectLoop(context))
            {
                _logger.LogWarning("Redirect loop detected for {RequestPath}", requestPath);
                return; // Stop if redirect loop detected
            }

            // Handle 405 Method Not Allowed specifically
            if (originalStatusCode == 405)
            {
                // Special case: If someone tries to GET the SendMessage endpoint, redirect to chat interface
                if (requestPath.Contains("/sendmessage"))
                {
                    _logger.LogInformation("GET request to SendMessage endpoint at {RequestPath}, redirecting to PromptSpark chat", requestPath);
                    RedirectWithProtection(context, "/PromptSpark/ChatCompletion");
                    return;
                }

                _logger.LogInformation("Method {Method} not allowed for {RequestPath}, redirecting to error page", 
                    context.Request.Method, requestPath);
                RedirectWithProtection(context, "/Error/405");
                return;
            }

            // Handle 404 redirects (existing logic)
            if (requestPath.StartsWith("/jshow"))
            {
                var newPath = requestPath.Replace("/jshow", "/TriviaSpark/JShow");
                RedirectWithProtection(context, newPath);
                return;
            }

            if (requestPath.StartsWith("/openai/"))
            {
                var newPath = requestPath.Replace("/openai/", "/PromptSpark/");
                RedirectWithProtection(context, newPath);
                return;
            }
            if (requestPath.StartsWith("/async/"))
            {
                var newPath = requestPath.Replace("/async/", "/AsyncSpark/");
                RedirectWithProtection(context, newPath);
                return;
            }
            
            if (requestPath.StartsWith("/webcms") || requestPath.StartsWith("/cms"))
            {
                var newPath = requestPath.Replace("/webcms", "/WebCMS").Replace("/cms", "/WebCMS");
                RedirectWithProtection(context, newPath);
                return;
            }

            var redirects = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "asyncspark/github", "/GitHubSpark" },
                { "GitHub", "/GitHubSpark" },
                { "PromptSpark", "/PromptSpark" },
                { "AsyncSpark", "/AsyncSpark" },
                { "prompt", "/PromptSpark" },
                { "async", "/AsyncSpark" },
                { "WebCMS", "/WebCMS" },
                { "cms", "/WebCMS" },
                { "blog", "/WebCMS" },
                { "content", "/WebCMS" },
            };
            foreach (var redirect in redirects)
            {
                if (requestPath.Contains(redirect.Key))
                {
                    RedirectWithProtection(context, redirect.Value);
                    return;
                }
            }
            _logger.LogWarning("No redirect found for {RequestPath}", requestPath);
            RedirectWithProtection(context, "/Error/404");
        }
    }

    private void RedirectWithProtection(HttpContext context, string newPath)
    {
        if (!context.Request.Path.Equals(newPath, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers.Append("X-Redirected", "true");
            context.Response.Redirect(newPath, permanent: true);
        }
    }

    private bool IsRedirectLoop(HttpContext context)
    {
        if (context.Request.Headers.ContainsKey("Referer"))
        {
            var referer = context.Request.Headers["Referer"].ToString();
            if (referer.Contains(context.Request.Path, StringComparison.OrdinalIgnoreCase))
            {
                return true; // Redirect loop detected
            }
        }

        if (context.Response.Headers.ContainsKey("X-Redirected"))
        {
            return true; // Redirect loop detected
        }

        return false;
    }
}

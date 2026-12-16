using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Filters;

namespace WebSpark.Portal.Filters;

/// <summary>Browser administration uses cookies; service clients use bearer tokens.</summary>
public sealed class CookieApiAntiforgeryFilter(IAntiforgery antiforgery) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (!HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method) &&
            !HttpMethods.IsOptions(http.Request.Method) &&
            !(await http.AuthenticateAsync("Bearer")).Succeeded &&
            (await http.AuthenticateAsync(IdentityConstants.ApplicationScheme)).Succeeded)
        {
            try { await antiforgery.ValidateRequestAsync(http); }
            catch (AntiforgeryValidationException) { context.Result = new BadRequestResult(); return; }
        }
        await next();
    }
}

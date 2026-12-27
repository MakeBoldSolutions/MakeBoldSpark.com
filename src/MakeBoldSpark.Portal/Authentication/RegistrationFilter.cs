using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace WebSpark.Portal.Authentication;

/// <summary>
/// Answers 404 for the pages that create an account, unless <see cref="Setting"/> is true.
/// An open sign-up form collects spam accounts, so it is closed by default.
/// </summary>
public sealed class RegistrationFilter(IConfiguration configuration) : IResourceFilter
{
    public const string Setting = "WebSpark:AllowRegistration";

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!configuration.GetValue<bool>(Setting)) context.Result = new NotFoundResult();
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}

using System.Security.Claims;
using Microsoft.Extensions.FileProviders;

var portalRoot = FindPortalRoot();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = portalRoot,
    WebRootPath = Path.Combine(portalRoot, "wwwroot")
});

builder.Environment.WebRootFileProvider = new PhysicalFileProvider(builder.Environment.WebRootPath);
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();

var app = builder.Build();
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    // A fictional local principal exercises the existing authenticated navigation branches.
    // This is not an authentication handler and does not sign in or access any real account.
    context.User = new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, "PromptSpark Razor fixture")],
        authenticationType: "PromptSparkRazorFixture"));
    await next();
});
app.MapGet("/health", () => Results.Ok("PromptSpark Razor fixture host"));
app.MapControllerRoute("areas", "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllers();
app.Run();

static string FindPortalRoot()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        var candidate = Path.Combine(directory.FullName, "src", "MakeBoldSpark.Portal");
        if (Directory.Exists(Path.Combine(candidate, "Areas", "PromptSpark", "Views")))
        {
            return candidate;
        }

        candidate = Path.Combine(directory.FullName, "src", "MakeBoldSpark.Portal");
        if (Directory.Exists(Path.Combine(candidate, "Areas", "PromptSpark", "Views")))
        {
            return candidate;
        }
    }

    throw new DirectoryNotFoundException("Could not locate source/WebSpark/WebSpark.Portal from the test host output path.");
}
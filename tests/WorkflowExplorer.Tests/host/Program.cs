using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
var portalRoot = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "../../../src/MakeBoldSpark.Portal"));
builder.Environment.WebRootPath = Path.Combine(portalRoot, "wwwroot");
var physical = new PhysicalFileProvider(builder.Environment.WebRootPath);
builder.Environment.WebRootFileProvider = new CompositeFileProvider(physical, new PortalFileProvider(physical));
builder.Services.AddControllersWithViews();

var app = builder.Build();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions { RequestPath = "/portal" });
app.MapGet("/health", () => Results.Ok("Workflow explorer test host"));
app.MapControllerRoute("areas", "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.Run();

// Mirror the production Razor library's asset prefix for append-version lookups.
sealed class PortalFileProvider(IFileProvider files) : IFileProvider
{
    private static string? Strip(string path) => path.TrimStart('/').StartsWith("portal/", StringComparison.Ordinal)
        ? path.TrimStart('/')["portal/".Length..] : null;
    public IFileInfo GetFileInfo(string subpath) => Strip(subpath) is { } path ? files.GetFileInfo(path) : new NotFoundFileInfo(subpath);
    public IDirectoryContents GetDirectoryContents(string subpath) => Strip(subpath) is { } path ? files.GetDirectoryContents(path) : NotFoundDirectoryContents.Singleton;
    public Microsoft.Extensions.Primitives.IChangeToken Watch(string filter) => files.Watch(Strip(filter) ?? filter);
}

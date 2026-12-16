namespace WebSpark.Portal.Services.Seo;

public interface ISitemapService
{
    Task<string> GenerateAsync(HttpContext context);
    Task<string> GenerateIndexAsync(HttpContext context);
    Task<string> GeneratePaginatedAsync(HttpContext context, int page);
}

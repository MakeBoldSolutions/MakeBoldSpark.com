using System.Text;
using System.Xml;

namespace WebSpark.Portal.Services.Seo;

public class SitemapService : ISitemapService
{
    private readonly EndpointDataSource _endpointDataSource;
    private readonly INavigationMetadataService _navigationMetadata;
    private readonly ILogger<SitemapService> _logger;
    private readonly HashSet<string> _ignoreSegments = new(StringComparer.OrdinalIgnoreCase){"identity","admin"};
    private const int MaxUrlsPerSitemap = 50000;

    public SitemapService(
        EndpointDataSource endpointDataSource, 
        INavigationMetadataService navigationMetadata,
        ILogger<SitemapService> logger)
    {
        _endpointDataSource = endpointDataSource;
        _navigationMetadata = navigationMetadata;
        _logger = logger;
    }

    public Task<string> GenerateAsync(HttpContext context)
    {
        var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}".TrimEnd('/');
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var endpoint in _endpointDataSource.Endpoints)
        {
            if (endpoint is RouteEndpoint re)
            {
                var routePattern = re.RoutePattern.RawText ?? string.Empty;
                if (routePattern.Contains("{")) continue; // skip parameterized patterns
                var path = "/" + routePattern.Trim('/');
                if (string.IsNullOrWhiteSpace(path) || path == "/") path = "/";
                // filter ignored segments
                var firstSegment = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (!string.IsNullOrEmpty(firstSegment) && _ignoreSegments.Contains(firstSegment)) continue;
                if (string.Equals(path, "/error", StringComparison.OrdinalIgnoreCase)) continue;
                urls.Add(path.ToLowerInvariant());
            }
        }

        // Add area roots manually for Index actions not enumerated due to parameters
        var areaRoots = new[]{"/promptspark","/asyncspark","/triviaspark","/recipespark","/webcms","/githubspark"};
        foreach(var a in areaRoots) urls.Add(a);

        var sb = new StringBuilder();
        var settings = new XmlWriterSettings{Indent=true,Encoding=Encoding.UTF8,OmitXmlDeclaration=false};
        using var xw = XmlWriter.Create(sb, settings);
        xw.WriteStartDocument();
        xw.WriteStartElement("urlset", "http://www.sitemaps.org/schemas/sitemap/0.9");
        // Add image namespace for rich sitemap support
        xw.WriteAttributeString("xmlns", "image", null, "http://www.google.com/schemas/sitemap-image/1.1");
        
        var now = DateTime.UtcNow.ToString("yyyy-MM-dd");
        
        foreach (var path in urls.OrderBy(u=>u))
        {
            // Get sitemap values from navigation.json
            var (priority, changeFreq, noIndex, ogImage) = _navigationMetadata.GetSitemapValues(path);
            
            // Skip pages marked with noIndex (like admin dashboards)
            if (noIndex)
            {
                _logger.LogDebug("Excluding {Path} from sitemap (noIndex=true)", path);
                continue;
            }
            
            xw.WriteStartElement("url");
            xw.WriteElementString("loc", baseUrl + path);
            xw.WriteElementString("lastmod", now);
            xw.WriteElementString("changefreq", changeFreq);
            xw.WriteElementString("priority", priority.ToString("F1"));
            
            // Add image:image entry if ogImage is available
            if (!string.IsNullOrWhiteSpace(ogImage))
            {
                var imageUrl = ogImage.StartsWith("http") ? ogImage : baseUrl + ogImage;
                xw.WriteStartElement("image", "image", "http://www.google.com/schemas/sitemap-image/1.1");
                xw.WriteElementString("image", "loc", "http://www.google.com/schemas/sitemap-image/1.1", imageUrl);
                xw.WriteEndElement(); // image:image
            }
            
            xw.WriteEndElement(); // url
        }
        xw.WriteEndElement(); // urlset
        xw.WriteEndDocument();
        xw.Flush();
        return Task.FromResult(sb.ToString());
    }
    
    public Task<string> GenerateIndexAsync(HttpContext context)
    {
        var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}".TrimEnd('/');
        var urls = GetAllUrls();
        
        // If total URLs <= MaxUrlsPerSitemap, redirect to single sitemap
        if (urls.Count <= MaxUrlsPerSitemap)
        {
            _logger.LogDebug("Total URLs ({Count}) below threshold, sitemap-index not needed", urls.Count);
            return GenerateAsync(context);
        }
        
        var pageCount = (int)Math.Ceiling((double)urls.Count / MaxUrlsPerSitemap);
        _logger.LogInformation("Generating sitemap index for {UrlCount} URLs across {PageCount} pages", urls.Count, pageCount);
        
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings{Indent=true,Encoding=Encoding.UTF8,OmitXmlDeclaration=false};
        using var xw = XmlWriter.Create(sb, settings);
        xw.WriteStartDocument();
        xw.WriteStartElement("sitemapindex", "http://www.sitemaps.org/schemas/sitemap/0.9");
        
        var lastmod = DateTime.UtcNow.ToString("yyyy-MM-dd");
        
        for (var i = 1; i <= pageCount; i++)
        {
            xw.WriteStartElement("sitemap");
            xw.WriteElementString("loc", $"{baseUrl}/sitemap-{i}.xml");
            xw.WriteElementString("lastmod", lastmod);
            xw.WriteEndElement(); // sitemap
        }
        
        xw.WriteEndElement(); // sitemapindex
        xw.WriteEndDocument();
        xw.Flush();
        return Task.FromResult(sb.ToString());
    }
    
    public Task<string> GeneratePaginatedAsync(HttpContext context, int page)
    {
        if (page < 1)
        {
            _logger.LogWarning("Invalid sitemap page number {Page}, defaulting to 1", page);
            page = 1;
        }
        
        var baseUrl = $"{context.Request.Scheme}://{context.Request.Host}".TrimEnd('/');
        var allUrls = GetAllUrls();
        
        // Calculate pagination
        var skip = (page - 1) * MaxUrlsPerSitemap;
        var pageUrls = allUrls.OrderBy(u => u).Skip(skip).Take(MaxUrlsPerSitemap).ToList();
        
        if (!pageUrls.Any())
        {
            _logger.LogWarning("Sitemap page {Page} has no URLs", page);
            return Task.FromResult(string.Empty);
        }
        
        _logger.LogDebug("Generating sitemap page {Page} with {UrlCount} URLs", page, pageUrls.Count);
        
        var sb = new StringBuilder();
        var settings = new XmlWriterSettings{Indent=true,Encoding=Encoding.UTF8,OmitXmlDeclaration=false};
        using var xw = XmlWriter.Create(sb, settings);
        xw.WriteStartDocument();
        xw.WriteStartElement("urlset", "http://www.sitemaps.org/schemas/sitemap/0.9");
        xw.WriteAttributeString("xmlns", "image", null, "http://www.google.com/schemas/sitemap-image/1.1");
        
        var now = DateTime.UtcNow.ToString("yyyy-MM-dd");
        
        foreach (var path in pageUrls)
        {
            var (priority, changeFreq, noIndex, ogImage) = _navigationMetadata.GetSitemapValues(path);
            
            if (noIndex) continue;
            
            xw.WriteStartElement("url");
            xw.WriteElementString("loc", baseUrl + path);
            xw.WriteElementString("lastmod", now);
            xw.WriteElementString("changefreq", changeFreq);
            xw.WriteElementString("priority", priority.ToString("F1"));
            
            if (!string.IsNullOrWhiteSpace(ogImage))
            {
                var imageUrl = ogImage.StartsWith("http") ? ogImage : baseUrl + ogImage;
                xw.WriteStartElement("image", "image", "http://www.google.com/schemas/sitemap-image/1.1");
                xw.WriteElementString("image", "loc", "http://www.google.com/schemas/sitemap-image/1.1", imageUrl);
                xw.WriteEndElement(); // image:image
            }
            
            xw.WriteEndElement(); // url
        }
        
        xw.WriteEndElement(); // urlset
        xw.WriteEndDocument();
        xw.Flush();
        return Task.FromResult(sb.ToString());
    }
    
    private List<string> GetAllUrls()
    {
        var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var endpoint in _endpointDataSource.Endpoints)
        {
            if (endpoint is RouteEndpoint re)
            {
                var routePattern = re.RoutePattern.RawText ?? string.Empty;
                if (routePattern.Contains("{")) continue;
                var path = "/" + routePattern.Trim('/');
                if (string.IsNullOrWhiteSpace(path) || path == "/") path = "/";
                var firstSegment = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                if (!string.IsNullOrEmpty(firstSegment) && _ignoreSegments.Contains(firstSegment)) continue;
                if (string.Equals(path, "/error", StringComparison.OrdinalIgnoreCase)) continue;
                urls.Add(path.ToLowerInvariant());
            }
        }

        var areaRoots = new[]{"/promptspark","/asyncspark","/triviaspark","/recipespark","/webcms","/githubspark"};
        foreach(var a in areaRoots) urls.Add(a);
        
        return [.. urls];
    }
}

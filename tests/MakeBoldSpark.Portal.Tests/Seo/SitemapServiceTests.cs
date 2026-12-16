using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Xml.Linq;
using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal.Tests.Seo;

[TestClass]
public class SitemapServiceTests
{
    private readonly Mock<ILogger<SitemapService>> _loggerMock;
    private readonly Mock<INavigationMetadataService> _navigationMetadataMock;
    private readonly Mock<EndpointDataSource> _endpointDataSourceMock;
    private readonly SitemapService _service;

    public SitemapServiceTests()
    {
        _loggerMock = new Mock<ILogger<SitemapService>>();
        _navigationMetadataMock = new Mock<INavigationMetadataService>();
        _endpointDataSourceMock = new Mock<EndpointDataSource>();
        
        // Setup default navigation metadata responses
        _navigationMetadataMock
            .Setup(n => n.GetSitemapValues(It.IsAny<string>()))
            .Returns((0.5m, "monthly", false, null));
        
        _service = new SitemapService(
            _endpointDataSourceMock.Object, 
            _navigationMetadataMock.Object,
            _loggerMock.Object);
    }

    [TestMethod]
    public async Task GenerateAsync_ProducesValidXml()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/", "/about", "/contact" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        result.Should().NotBeNullOrEmpty();
        var xml = XDocument.Parse(result);
        xml.Root.Should().NotBeNull();
        xml.Root!.Name.LocalName.Should().Be("urlset");
    }

    [TestMethod]
    public async Task GenerateAsync_IncludesUrlElements()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/", "/about", "/contact" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var urlElements = xml.Descendants().Where(e => e.Name.LocalName == "url").ToList();
        urlElements.Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [TestMethod]
    public async Task GenerateAsync_IncludesRequiredSitemapElements()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var firstUrl = xml.Descendants().First(e => e.Name.LocalName == "url");
        
        firstUrl.Element(XName.Get("loc", "http://www.sitemaps.org/schemas/sitemap/0.9")).Should().NotBeNull();
        firstUrl.Element(XName.Get("lastmod", "http://www.sitemaps.org/schemas/sitemap/0.9")).Should().NotBeNull();
        firstUrl.Element(XName.Get("changefreq", "http://www.sitemaps.org/schemas/sitemap/0.9")).Should().NotBeNull();
        firstUrl.Element(XName.Get("priority", "http://www.sitemaps.org/schemas/sitemap/0.9")).Should().NotBeNull();
    }

    [TestMethod]
    public async Task GenerateAsync_UsesPriorityFromNavigationMetadata()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        _navigationMetadataMock
            .Setup(n => n.GetSitemapValues("/"))
            .Returns((1.0m, "daily", false, null));
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
        var priority = xml.Descendants(ns + "priority").First().Value;
        priority.Should().Be("1.0");
    }

    [TestMethod]
    public async Task GenerateAsync_UsesChangeFreqFromNavigationMetadata()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        _navigationMetadataMock
            .Setup(n => n.GetSitemapValues("/"))
            .Returns((1.0m, "daily", false, null));
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
        var changefreq = xml.Descendants(ns + "changefreq").First().Value;
        changefreq.Should().Be("daily");
    }

    [TestMethod]
    public async Task GenerateAsync_ExcludesNoIndexPages()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/", "/admin" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        _navigationMetadataMock
            .Setup(n => n.GetSitemapValues("/"))
            .Returns((1.0m, "weekly", false, null));
        
        _navigationMetadataMock
            .Setup(n => n.GetSitemapValues("/admin"))
            .Returns((0.5m, "monthly", true, null)); // noIndex = true
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
        var locElements = xml.Descendants(ns + "loc").Select(e => e.Value).ToList();
        
        locElements.Should().Contain(loc => loc.EndsWith("/"));
        locElements.Should().NotContain(loc => loc.EndsWith("/admin"));
    }

    [TestMethod]
    public async Task GenerateAsync_IncludesImageNamespace()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var imageNamespace = xml.Root!.Attributes()
            .FirstOrDefault(a => a.Name.LocalName == "image" && a.Name.NamespaceName == "http://www.w3.org/2000/xmlns/");
        
        imageNamespace.Should().NotBeNull();
        imageNamespace!.Value.Should().Be("http://www.google.com/schemas/sitemap-image/1.1");
    }

    [TestMethod]
    public async Task GenerateAsync_IncludesImageEntriesWhenOgImagePresent()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        _navigationMetadataMock
            .Setup(n => n.GetSitemapValues("/"))
            .Returns((1.0m, "weekly", false, "/dist/img/home.png"));
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var imageNs = XNamespace.Get("http://www.google.com/schemas/sitemap-image/1.1");
        var imageElements = xml.Descendants(imageNs + "image").ToList();
        
        imageElements.Should().HaveCount(1);
        
        var imageLoc = imageElements.First().Element(imageNs + "loc");
        imageLoc.Should().NotBeNull();
        imageLoc!.Value.Should().Contain("/dist/img/home.png");
    }

    [TestMethod]
    public async Task GenerateIndexAsync_WithFewUrls_ReturnsSingleSitemap()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/", "/about" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateIndexAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        xml.Root!.Name.LocalName.Should().Be("urlset"); // Should return regular sitemap, not index
    }

    [TestMethod]
    public async Task GenerateIndexAsync_WithManyUrls_ReturnsSitemapIndex()
    {
        // Arrange - Create 50,001 URLs to trigger index generation
        var urls = Enumerable.Range(1, 50001).Select(i => $"/page-{i}").ToArray();
        var endpoints = CreateMockEndpoints(urls);
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateIndexAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        xml.Root!.Name.LocalName.Should().Be("sitemapindex");
        
        var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
        var sitemapElements = xml.Descendants(ns + "sitemap").ToList();
        sitemapElements.Should().HaveCount(2); // 50,001 URLs = 2 pages
    }

    [TestMethod]
    public async Task GeneratePaginatedAsync_Page1_ReturnsFirstBatch()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/page1", "/page2", "/page3" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GeneratePaginatedAsync(context, 1);

        // Assert
        result.Should().NotBeNullOrEmpty();
        var xml = XDocument.Parse(result);
        xml.Root!.Name.LocalName.Should().Be("urlset");
    }

    [TestMethod]
    public async Task GeneratePaginatedAsync_InvalidPage_ReturnsEmpty()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GeneratePaginatedAsync(context, 999);

        // Assert
        result.Should().BeEmpty(); // Page 999 doesn't exist
    }

    [TestMethod]
    public async Task GenerateAsync_LastModUsesCurrentDate()
    {
        // Arrange
        var endpoints = CreateMockEndpoints(new[] { "/" });
        _endpointDataSourceMock.Setup(e => e.Endpoints).Returns(endpoints);
        
        var context = CreateHttpContext();

        // Act
        var result = await _service.GenerateAsync(context);

        // Assert
        var xml = XDocument.Parse(result);
        var ns = XNamespace.Get("http://www.sitemaps.org/schemas/sitemap/0.9");
        var lastmod = xml.Descendants(ns + "lastmod").First().Value;
        
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        lastmod.Should().Be(today);
    }

    private static HttpContext CreateHttpContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("webspark.test");
        return context;
    }

    private static IReadOnlyList<Endpoint> CreateMockEndpoints(string[] paths)
    {
        var endpoints = new List<Endpoint>();
        
        foreach (var path in paths)
        {
            var pattern = RoutePatternFactory.Parse(path.TrimStart('/'));
            var endpoint = new RouteEndpoint(
                requestDelegate: context => Task.CompletedTask,
                routePattern: pattern,
                order: 0,
                metadata: EndpointMetadataCollection.Empty,
                displayName: $"Test endpoint for {path}");
            
            endpoints.Add(endpoint);
        }
        
        return endpoints;
    }
}

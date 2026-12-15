using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using WebSpark.Portal.Services.Seo;
using WebSpark.Portal.Utilities;

namespace WebSpark.Portal.Tests.Seo;

[TestClass]
public class NavigationMetadataServiceTests : IDisposable
{
    private readonly Mock<ILogger<NavigationMetadataService>> _loggerMock;
    private readonly Mock<IWebHostEnvironment> _envMock;
    private readonly string _testDirectory;
    private readonly NavigationMetadataService _service;

    public NavigationMetadataServiceTests()
    {
        _loggerMock = new Mock<ILogger<NavigationMetadataService>>();
        _envMock = new Mock<IWebHostEnvironment>();
        
        // Create temp directory for test navigation.json
        _testDirectory = Path.Combine(Path.GetTempPath(), $"WebSparkTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testDirectory);
        
        _envMock.Setup(e => e.ContentRootPath).Returns(_testDirectory);
        _envMock.Setup(e => e.EnvironmentName).Returns("Test");
        
        _service = new NavigationMetadataService(_envMock.Object, _loggerMock.Object);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    private void SetupNavigationJson(List<MenuItem> menuItems)
    {
        var viewsDir = Path.Combine(_testDirectory, "Views", "Shared");
        Directory.CreateDirectory(viewsDir);
        
        var navigationMenu = new NavigationMenu { MenuItems = menuItems };
        var json = System.Text.Json.JsonSerializer.Serialize(navigationMenu, new System.Text.Json.JsonSerializerOptions 
        { 
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });
        
        File.WriteAllText(Path.Combine(viewsDir, "navigation.json"), json);
    }

    [DataTestMethod]
    [DataRow("/about", "About WebSpark", "Learn about WebSpark platform", "about,company,team")]
    [DataRow("/About", "About WebSpark", "Learn about WebSpark platform", "about,company,team")]
    [DataRow("/ABOUT", "About WebSpark", "Learn about WebSpark platform", "about,company,team")]
    public void TryMatch_ExactMatch_IsCaseInsensitive(string path, string expectedTitle, string expectedDescription, string expectedKeywords)
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new()
            {
                Url = "/about",
                Title = expectedTitle,
                Description = expectedDescription,
                Keywords = expectedKeywords,
                OgImage = "/img/about.png"
            }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch(path);

        // Assert
        title.Should().Be(expectedTitle);
        description.Should().Be(expectedDescription);
        keywords.Should().Be(expectedKeywords);
        ogImage.Should().Be("/img/about.png");
    }

    [DataTestMethod]
    [DataRow("/blog/2024/my-post", "/blog", "Blog", "Read our latest articles", "blog,articles,news")]
    [DataRow("/blog/category/tech", "/blog", "Blog", "Read our latest articles", "blog,articles,news")]
    [DataRow("/blog/", "/blog", "Blog", "Read our latest articles", "blog,articles,news")]
    public void TryMatch_PrefixMatch_ReturnsClosestMatch(string path, string matchedPath, string expectedTitle, string expectedDescription, string expectedKeywords)
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new() { Url = matchedPath, Title = expectedTitle, Description = expectedDescription, Keywords = expectedKeywords },
            new() { Url = "/", Title = "Home", Description = "Welcome to WebSpark", Keywords = "home,webspark" }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch(path);

        // Assert
        title.Should().Be(expectedTitle);
        description.Should().Be(expectedDescription);
        keywords.Should().Be(expectedKeywords);
    }

    [TestMethod]
    public void TryMatch_NoMatch_ReturnsEmptyTuple()
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new() { Url = "/about", Title = "About", Description = "About page", Keywords = "about" }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch("/nonexistent");

        // Assert
        title.Should().BeNull();
        description.Should().BeNull();
        keywords.Should().BeNull();
        ogImage.Should().BeNull();
    }

    [DataTestMethod]
    [DataRow("/blog/2024/post", "/blog", "/blog/2024")]
    [DataRow("/docs/api/v1/users", "/docs", "/docs/api")]
    public void TryMatch_HierarchicalFallback_PrefersLongestPrefix(string path, string shorterPath, string longerPath)
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new() { Url = shorterPath, Title = "Short", Description = "Short prefix", Keywords = "short" },
            new() { Url = longerPath, Title = "Long", Description = "Long prefix", Keywords = "long" }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch(path);

        // Assert
        title.Should().Be("Long", "longer prefix should be preferred");
        description.Should().Be("Long prefix");
        keywords.Should().Be("long");
    }

    [TestMethod]
    public void TryMatch_WithChildren_SearchesNestedItems()
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new()
            {
                Url = "/products",
                Title = "Products",
                Description = "Our products",
                Keywords = "products",
                Children = new List<MenuItem>
                {
                    new() { Url = "/products/software", Title = "Software", Description = "Software products", Keywords = "software" }
                }
            }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch("/products/software");

        // Assert
        title.Should().Be("Software");
        description.Should().Be("Software products");
        keywords.Should().Be("software");
    }

    [TestMethod]
    public void TryMatch_EmptyPath_ReturnsEmptyTuple()
    {
        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch(string.Empty);

        // Assert
        title.Should().BeNull();
        description.Should().BeNull();
        keywords.Should().BeNull();
        ogImage.Should().BeNull();
    }

    [TestMethod]
    public void TryMatch_NullPath_ReturnsEmptyTuple()
    {
        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch(null!);

        // Assert
        title.Should().BeNull();
        description.Should().BeNull();
        keywords.Should().BeNull();
        ogImage.Should().BeNull();
    }

    [TestMethod]
    public void TryMatch_PathWithQueryString_IgnoresQueryString()
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new()
            {
                Url = "/search",
                Title = "Search",
                Description = "Search page",
                Keywords = "search"
            }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch("/search?q=test");

        // Assert
        title.Should().Be("Search");
        description.Should().Be("Search page");
        keywords.Should().Be("search");
    }

    [TestMethod]
    public void TryMatch_PathWithFragment_IgnoresFragment()
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new()
            {
                Url = "/docs",
                Title = "Documentation",
                Description = "Docs page",
                Keywords = "docs"
            }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch("/docs#section");

        // Assert
        title.Should().Be("Documentation");
        description.Should().Be("Docs page");
        keywords.Should().Be("docs");
    }

    [TestMethod]
    public void TryMatch_LogsCacheMiss_OnlyOnce()
    {
        // Arrange
        var menuItems = new List<MenuItem>();
        SetupNavigationJson(menuItems);

        // Act
        _service.TryMatch("/missing-page");
        _service.TryMatch("/missing-page");
        _service.TryMatch("/missing-page");

        // Assert - should only log once due to HashSet deduplication
        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("SEO metadata cache miss for path /missing-page")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [DataTestMethod]
    [DataRow("/about/", "/about")]
    [DataRow("/About/", "/about")]
    [DataRow("/ABOUT/", "/about")]
    public void TryMatch_TrailingSlash_NormalizedCorrectly(string pathWithSlash, string pathWithoutSlash)
    {
        // Arrange
        var menuItems = new List<MenuItem>
        {
            new()
            {
                Url = pathWithoutSlash,
                Title = "About",
                Description = "About page",
                Keywords = "about"
            }
        };
        SetupNavigationJson(menuItems);

        // Act
        var (title, description, keywords, ogImage) = _service.TryMatch(pathWithSlash);

        // Assert
        title.Should().Be("About");
        description.Should().Be("About page");
        keywords.Should().Be("about");
    }
}

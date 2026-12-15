using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal.Tests.Seo;

[TestClass]
public class PaginationMetadataServiceTests
{
    private readonly Mock<ILogger<PaginationMetadataService>> _mockLogger;
    private readonly SeoOptions _seoOptions;
    private readonly PaginationMetadataService _service;

    public PaginationMetadataServiceTests()
    {
        _mockLogger = new Mock<ILogger<PaginationMetadataService>>();
        _seoOptions = new SeoOptions
        {
            RemoveTrailingSlash = true,
            EnforceLowercaseUrls = true
        };
        var options = Options.Create(_seoOptions);
        _service = new PaginationMetadataService(options, _mockLogger.Object);
    }

    [TestMethod]
    public void GetPaginationUrls_FirstPage_ReturnsOnlyNextUrl()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 1;
        var totalPages = 5;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().BeNull();
        nextUrl.Should().Be("/blog?page=2");
    }

    [TestMethod]
    public void GetPaginationUrls_MiddlePage_ReturnsBothUrls()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 3;
        var totalPages = 5;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().Be("/blog?page=2");
        nextUrl.Should().Be("/blog?page=4");
    }

    [TestMethod]
    public void GetPaginationUrls_LastPage_ReturnsOnlyPrevUrl()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 5;
        var totalPages = 5;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().Be("/blog?page=4");
        nextUrl.Should().BeNull();
    }

    [TestMethod]
    public void GetPaginationUrls_SecondPage_PrevUrlDoesNotIncludePageParam()
    {
        // Arrange - page 2 going back to page 1 should not have ?page=1
        var basePath = "/blog";
        var currentPage = 2;
        var totalPages = 5;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().Be("/blog"); // No ?page=1 for first page
        nextUrl.Should().Be("/blog?page=3");
    }

    [TestMethod]
    public void GetPaginationUrls_WithQueryParams_PreservesParams()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 2;
        var totalPages = 3;
        var queryParams = new Dictionary<string, string>
        {
            { "category", "technology" },
            { "search", "seo tips" }
        };

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages, queryParams);

        // Assert
        prevUrl.Should().Be("/blog?category=technology&search=seo%20tips");
        nextUrl.Should().Be("/blog?category=technology&search=seo%20tips&page=3");
    }

    [TestMethod]
    public void GetPaginationUrls_WithQueryParams_SortsParamsAlphabetically()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 2;
        var totalPages = 3;
        var queryParams = new Dictionary<string, string>
        {
            { "search", "test" },
            { "category", "tech" },
            { "author", "john" }
        };

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages, queryParams);

        // Assert
        prevUrl.Should().Be("/blog?author=john&category=tech&search=test");
        nextUrl.Should().Be("/blog?author=john&category=tech&search=test&page=3");
    }

    [TestMethod]
    public void GetPaginationUrls_SinglePage_ReturnsNullUrls()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 1;
        var totalPages = 1;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().BeNull();
        nextUrl.Should().BeNull();
    }

    [TestMethod]
    public void GetPaginationUrls_NormalizesPath_RemovesTrailingSlash()
    {
        // Arrange
        var basePath = "/blog/";
        var currentPage = 2;
        var totalPages = 3;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().Be("/blog");
        nextUrl.Should().Be("/blog?page=3");
    }

    [TestMethod]
    public void GetPaginationUrls_NormalizesPath_EnforcesLowercase()
    {
        // Arrange
        var basePath = "/Blog/Posts";
        var currentPage = 2;
        var totalPages = 3;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().Be("/blog/posts");
        nextUrl.Should().Be("/blog/posts?page=3");
    }

    [TestMethod]
    public void GetPaginationUrls_InvalidCurrentPage_DefaultsToPageOne()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 0;
        var totalPages = 5;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().BeNull(); // Page 1 has no previous
        nextUrl.Should().Be("/blog?page=2");
    }

    [TestMethod]
    public void GetPaginationUrls_InvalidTotalPages_ReturnsNullUrls()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 1;
        var totalPages = 0;

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages);

        // Assert
        prevUrl.Should().BeNull();
        nextUrl.Should().BeNull();
    }

    [TestMethod]
    public void GetPaginationUrls_NullBasePath_ThrowsArgumentException()
    {
        // Arrange
        string? basePath = null;
        var currentPage = 1;
        var totalPages = 5;

        // Act
        Action act = () => _service.GetPaginationUrls(basePath!, currentPage, totalPages);

        // Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Base path cannot be null or empty*");
    }

    [TestMethod]
    public void GetPaginationUrls_EmptyQueryParams_DoesNotAddQuestionMark()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 1;
        var totalPages = 2;
        var queryParams = new Dictionary<string, string>();

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages, queryParams);

        // Assert
        nextUrl.Should().Be("/blog?page=2");
    }

    [TestMethod]
    public void GetPaginationUrls_SpecialCharactersInParams_EncodesCorrectly()
    {
        // Arrange
        var basePath = "/blog";
        var currentPage = 1;
        var totalPages = 2;
        var queryParams = new Dictionary<string, string>
        {
            { "search", "C# & .NET" },
            { "tag", "asp.net/core" }
        };

        // Act
        var (prevUrl, nextUrl) = _service.GetPaginationUrls(basePath, currentPage, totalPages, queryParams);

        // Assert
        nextUrl.Should().Contain("search=C%23%20%26%20.NET");
        nextUrl.Should().Contain("tag=asp.net%2Fcore");
    }
}

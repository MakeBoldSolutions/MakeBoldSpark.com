using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal.Tests.Seo;

/// <summary>
/// Tests for SeoOptions configuration class
/// Quick win: Simple POCO with no dependencies
/// </summary>
[TestClass]
public class SeoOptionsTests
{
    [TestMethod]
    public void DefaultConstructor_SetsBaseUrl()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.BaseUrl.Should().Be("https://makeboldspark.com");
    }

    [TestMethod]
    public void DefaultConstructor_SetsSiteName()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.SiteName.Should().Be("Make Bold Spark");
    }

    [TestMethod]
    public void DefaultConstructor_SetsDefaultDescription()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.DefaultDescription.Should().Be("Make Bold Spark - A modular .NET web application with AI integration.");
    }

    [TestMethod]
    public void DefaultConstructor_SetsDefaultKeywords()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.DefaultKeywords.Should().Be("make bold spark, asp.net core, ai, openai, recipes, trivia");
    }

    [TestMethod]
    public void DefaultConstructor_SetsDefaultOgImage()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.DefaultOgImage.Should().Be("/assets/makebold/logos/make-bold-solutions-vertical.png");
    }

    [TestMethod]
    public void DefaultConstructor_SetsTwitterHandle()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.TwitterHandle.Should().Be("markhazleton");
    }

    [TestMethod]
    public void DefaultConstructor_SetsOrganizationName()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.OrganizationName.Should().Be("Make Bold Spark");
    }

    [TestMethod]
    public void DefaultConstructor_SetsOrganizationLogo()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.OrganizationLogo.Should().Be("/dist/img/logo.png");
    }

    [TestMethod]
    public void DefaultConstructor_SetsContactEmail()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.ContactEmail.Should().Be("contact@markhazleton.com");
    }

    [TestMethod]
    public void DefaultConstructor_SetsSocialProfiles()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.SocialProfiles.Should().HaveCount(3);
        options.SocialProfiles.Should().Contain("https://twitter.com/markhazleton");
        options.SocialProfiles.Should().Contain("https://linkedin.com/in/markhazleton");
        options.SocialProfiles.Should().Contain("https://github.com/markhazleton");
    }

    [TestMethod]
    public void DefaultConstructor_SetsGoogleAnalyticsId()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.GoogleAnalyticsId.Should().Be("G-RY77Z11S9E");
    }

    [TestMethod]
    public void DefaultConstructor_SetsForbiddenCanonicalParams()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.ForbiddenCanonicalParams.Should().NotBeEmpty();
        options.ForbiddenCanonicalParams.Should().Contain("utm_source");
        options.ForbiddenCanonicalParams.Should().Contain("fbclid");
        options.ForbiddenCanonicalParams.Should().Contain("gclid");
    }

    [TestMethod]
    public void DefaultConstructor_EnablesTrailingSlashRemoval()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.RemoveTrailingSlash.Should().BeTrue();
    }

    [TestMethod]
    public void DefaultConstructor_EnablesLowercaseUrls()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.EnforceLowercaseUrls.Should().BeTrue();
    }

    [TestMethod]
    public void DefaultConstructor_DisablesSiteSearch()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.HasSiteSearch.Should().BeFalse();
    }

    [TestMethod]
    public void DefaultConstructor_SetsSearchUrlTemplate()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.SearchUrlTemplate.Should().Be("/search?q={search_term_string}");
    }

    [TestMethod]
    public void DefaultConstructor_SetsVerificationCodesAsEmpty()
    {
        // Arrange & Act
        var options = new SeoOptions();

        // Assert
        options.GoogleSiteVerification.Should().BeEmpty();
        options.BingSiteVerification.Should().BeEmpty();
        options.YandexVerification.Should().BeEmpty();
    }

    [TestMethod]
    public void BaseUrl_CanBeOverridden()
    {
        // Arrange
        var options = new SeoOptions
        {
            BaseUrl = "https://custom.example.com"
        };

        // Act & Assert
        options.BaseUrl.Should().Be("https://custom.example.com");
    }

    [TestMethod]
    public void SiteName_CanBeOverridden()
    {
        // Arrange
        var options = new SeoOptions
        {
            SiteName = "Custom Site"
        };

        // Act & Assert
        options.SiteName.Should().Be("Custom Site");
    }

    [TestMethod]
    public void DefaultDescription_CanBeOverridden()
    {
        // Arrange
        const string customDescription = "Custom description for SEO";
        var options = new SeoOptions
        {
            DefaultDescription = customDescription
        };

        // Act & Assert
        options.DefaultDescription.Should().Be(customDescription);
    }

    [TestMethod]
    public void DefaultKeywords_CanBeOverridden()
    {
        // Arrange
        const string customKeywords = "custom, keywords, seo";
        var options = new SeoOptions
        {
            DefaultKeywords = customKeywords
        };

        // Act & Assert
        options.DefaultKeywords.Should().Be(customKeywords);
    }

    [TestMethod]
    public void TwitterHandle_CanBeOverridden()
    {
        // Arrange
        var options = new SeoOptions
        {
            TwitterHandle = "customhandle"
        };

        // Act & Assert
        options.TwitterHandle.Should().Be("customhandle");
    }

    [TestMethod]
    public void SocialProfiles_CanBeModified()
    {
        // Arrange
        var options = new SeoOptions();
        options.SocialProfiles.Add("https://facebook.com/custom");

        // Act & Assert
        options.SocialProfiles.Should().HaveCount(4);
        options.SocialProfiles.Should().Contain("https://facebook.com/custom");
    }

    [TestMethod]
    public void ForbiddenCanonicalParams_CanBeModified()
    {
        // Arrange
        var options = new SeoOptions();
        var originalCount = options.ForbiddenCanonicalParams.Count;
        options.ForbiddenCanonicalParams.Add("custom_param");

        // Act & Assert
        options.ForbiddenCanonicalParams.Should().HaveCount(originalCount + 1);
        options.ForbiddenCanonicalParams.Should().Contain("custom_param");
    }

    [TestMethod]
    public void RemoveTrailingSlash_CanBeDisabled()
    {
        // Arrange
        var options = new SeoOptions
        {
            RemoveTrailingSlash = false
        };

        // Act & Assert
        options.RemoveTrailingSlash.Should().BeFalse();
    }

    [TestMethod]
    public void EnforceLowercaseUrls_CanBeDisabled()
    {
        // Arrange
        var options = new SeoOptions
        {
            EnforceLowercaseUrls = false
        };

        // Act & Assert
        options.EnforceLowercaseUrls.Should().BeFalse();
    }

    [TestMethod]
    public void HasSiteSearch_CanBeEnabled()
    {
        // Arrange
        var options = new SeoOptions
        {
            HasSiteSearch = true
        };

        // Act & Assert
        options.HasSiteSearch.Should().BeTrue();
    }

    [TestMethod]
    public void VerificationCodes_CanBeSet()
    {
        // Arrange
        var options = new SeoOptions
        {
            GoogleSiteVerification = "google123",
            BingSiteVerification = "bing456",
            YandexVerification = "yandex789"
        };

        // Act & Assert
        options.GoogleSiteVerification.Should().Be("google123");
        options.BingSiteVerification.Should().Be("bing456");
        options.YandexVerification.Should().Be("yandex789");
    }

    [TestMethod]
    public void GoogleAnalyticsId_CanBeOverridden()
    {
        // Arrange
        var options = new SeoOptions
        {
            GoogleAnalyticsId = "G-CUSTOM123"
        };

        // Act & Assert
        options.GoogleAnalyticsId.Should().Be("G-CUSTOM123");
    }
}

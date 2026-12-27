namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Global SEO configuration settings for WebSpark.Portal
/// </summary>
public class SeoOptions
{
    /// <summary>
    /// Base URL for canonical links and structured data (e.g., "https://makeboldspark.com")
    /// </summary>
    public string BaseUrl { get; set; } = "https://makeboldspark.com";

    /// <summary>
    /// Default site name appended to page titles
    /// </summary>
    public string SiteName { get; set; } = "Make Bold Spark";

    /// <summary>
    /// Default meta description if none specified
    /// </summary>
    public string DefaultDescription { get; set; } = "Make Bold Spark - A modular .NET web application with AI integration.";

    /// <summary>
    /// Default keywords if none specified
    /// </summary>
    public string DefaultKeywords { get; set; } = "make bold spark, asp.net core, ai, openai, recipes, trivia";

    /// <summary>
    /// Default Open Graph image (relative or absolute URL)
    /// </summary>
    public string DefaultOgImage { get; set; } = "/assets/makebold/logos/make-bold-solutions-vertical.png";

    /// <summary>
    /// Twitter handle (without @)
    /// </summary>
    public string TwitterHandle { get; set; } = "markhazleton";

    /// <summary>
    /// Organization name for Schema.org
    /// </summary>
    public string OrganizationName { get; set; } = "Make Bold Spark";

    /// <summary>
    /// Organization logo URL for Schema.org
    /// </summary>
    public string OrganizationLogo { get; set; } = "/dist/img/logo.png";

    /// <summary>
    /// Contact email for Schema.org
    /// </summary>
    public string ContactEmail { get; set; } = "contact@markhazleton.com";

    /// <summary>
    /// Social media profile URLs
    /// </summary>
    public List<string> SocialProfiles { get; set; } =
    [
        "https://twitter.com/markhazleton",
        "https://linkedin.com/in/markhazleton",
        "https://github.com/markhazleton"
    ];

    /// <summary>
    /// Google Search Console verification code
    /// </summary>
    public string GoogleSiteVerification { get; set; } = string.Empty;

    /// <summary>
    /// Bing Webmaster Tools verification code
    /// </summary>
    public string BingSiteVerification { get; set; } = string.Empty;

    /// <summary>
    /// Yandex Webmaster verification code
    /// </summary>
    public string YandexVerification { get; set; } = string.Empty;

    /// <summary>
    /// Google Analytics Measurement ID (e.g., G-XXXXXXXXXX)
    /// </summary>
    public string GoogleAnalyticsId { get; set; } = "G-RY77Z11S9E";

    /// <summary>
    /// Query parameters that should always be stripped from canonical URLs
    /// </summary>
    public List<string> ForbiddenCanonicalParams { get; set; } =
    [
        "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content",
        "fbclid", "gclid", "msclkid",
        "sessionId", "sid", "PHPSESSID",
        "_", "timestamp", "nocache"
    ];

    /// <summary>
    /// Whether to enforce trailing slash removal (except root)
    /// </summary>
    public bool RemoveTrailingSlash { get; set; } = true;

    /// <summary>
    /// Whether to enforce lowercase URLs in canonical tags
    /// </summary>
    public bool EnforceLowercaseUrls { get; set; } = true;

    /// <summary>
    /// Whether site search exists (for WebSite schema SearchAction)
    /// </summary>
    public bool HasSiteSearch { get; set; } = false;

    /// <summary>
    /// Search URL template (e.g., "/search?q={search_term_string}")
    /// </summary>
    public string SearchUrlTemplate { get; set; } = "/search?q={search_term_string}";
}

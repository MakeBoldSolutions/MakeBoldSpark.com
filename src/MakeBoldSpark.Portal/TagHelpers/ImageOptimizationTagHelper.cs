using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text;

namespace WebSpark.Portal.TagHelpers;

/// <summary>
/// Tag helper that enforces image optimization best practices:
/// - Required alt attributes
/// - Responsive srcset generation
/// - Width/height attributes (prevents CLS)
/// - Lazy loading
/// - WebP format support with fallback
/// </summary>
[HtmlTargetElement("img", Attributes = "optimize")]
public class ImageOptimizationTagHelper : TagHelper
{
    private readonly ILogger<ImageOptimizationTagHelper> _logger;
    private readonly IWebHostEnvironment _env;

    /// <summary>
    /// Original image source path
    /// </summary>
    [HtmlAttributeName("src")]
    public string? Src { get; set; }

    /// <summary>
    /// Alt text for accessibility (REQUIRED)
    /// </summary>
    [HtmlAttributeName("alt")]
    public string? Alt { get; set; }

    /// <summary>
    /// Image width in pixels
    /// </summary>
    [HtmlAttributeName("width")]
    public int? Width { get; set; }

    /// <summary>
    /// Image height in pixels
    /// </summary>
    [HtmlAttributeName("height")]
    public int? Height { get; set; }

    /// <summary>
    /// CSS class names
    /// </summary>
    [HtmlAttributeName("class")]
    public string? CssClass { get; set; }

    /// <summary>
    /// Enable lazy loading (default: true)
    /// </summary>
    [HtmlAttributeName("lazy")]
    public bool Lazy { get; set; } = true;

    /// <summary>
    /// Generate responsive srcset (default: true)
    /// </summary>
    [HtmlAttributeName("responsive")]
    public bool Responsive { get; set; } = true;

    /// <summary>
    /// Generate WebP picture element (default: true)
    /// </summary>
    [HtmlAttributeName("webp")]
    public bool UseWebP { get; set; } = true;

    /// <summary>
    /// Responsive breakpoints (widths in pixels)
    /// </summary>
    [HtmlAttributeName("breakpoints")]
    public string? Breakpoints { get; set; }

    public ImageOptimizationTagHelper(
        ILogger<ImageOptimizationTagHelper> logger,
        IWebHostEnvironment env)
    {
        _logger = logger;
        _env = env;
    }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        // Validate required attributes
        if (string.IsNullOrWhiteSpace(Src))
        {
            _logger.LogError("Image tag missing required 'src' attribute");
            output.SuppressOutput();
            return;
        }

        if (string.IsNullOrWhiteSpace(Alt))
        {
            _logger.LogError("Image tag missing required 'alt' attribute for accessibility: {Src}", Src);
            // For development, show a warning. In production, this should fail the build.
            Alt = "WARNING: Missing alt text";
        }

        // Enforce width/height for CLS prevention
        if (!Width.HasValue || !Height.HasValue)
        {
            _logger.LogWarning("Image missing width/height attributes (causes CLS): {Src}", Src);
        }

        // Generate optimized output
        if (UseWebP && Responsive)
        {
            GeneratePictureElement(output);
        }
        else if (Responsive)
        {
            GenerateResponsiveImg(output);
        }
        else
        {
            GenerateSimpleImg(output);
        }
    }

    private void GeneratePictureElement(TagHelperOutput output)
    {
        output.TagName = "picture";
        output.TagMode = TagMode.StartTagAndEndTag;

        var sb = new StringBuilder();

        // WebP source with srcset
        var webpSrc = GetWebPPath(Src!);
        if (Responsive)
        {
            var webpSrcset = GenerateSrcSet(webpSrc);
            sb.AppendLine($"<source type=\"image/webp\" srcset=\"{webpSrcset}\" />");
        }
        else
        {
            sb.AppendLine($"<source type=\"image/webp\" srcset=\"{webpSrc}\" />");
        }

        // Fallback img tag
        sb.Append($"<img src=\"{Src}\"");
        sb.Append($" alt=\"{Alt}\"");

        if (Width.HasValue)
            sb.Append($" width=\"{Width}\"");

        if (Height.HasValue)
            sb.Append($" height=\"{Height}\"");

        if (!string.IsNullOrWhiteSpace(CssClass))
            sb.Append($" class=\"{CssClass}\"");

        if (Lazy)
            sb.Append(" loading=\"lazy\"");

        if (Responsive)
        {
            var srcset = GenerateSrcSet(Src!);
            sb.Append($" srcset=\"{srcset}\"");
        }

        sb.Append(" />");

        output.Content.SetHtmlContent(sb.ToString());
    }

    private void GenerateResponsiveImg(TagHelperOutput output)
    {
        output.TagName = "img";
        output.Attributes.SetAttribute("src", Src);
        output.Attributes.SetAttribute("alt", Alt);

        if (Width.HasValue)
            output.Attributes.SetAttribute("width", Width);

        if (Height.HasValue)
            output.Attributes.SetAttribute("height", Height);

        if (!string.IsNullOrWhiteSpace(CssClass))
            output.Attributes.SetAttribute("class", CssClass);

        if (Lazy)
            output.Attributes.SetAttribute("loading", "lazy");

        var srcset = GenerateSrcSet(Src!);
        output.Attributes.SetAttribute("srcset", srcset);
    }

    private void GenerateSimpleImg(TagHelperOutput output)
    {
        output.TagName = "img";
        output.Attributes.SetAttribute("src", Src);
        output.Attributes.SetAttribute("alt", Alt);

        if (Width.HasValue)
            output.Attributes.SetAttribute("width", Width);

        if (Height.HasValue)
            output.Attributes.SetAttribute("height", Height);

        if (!string.IsNullOrWhiteSpace(CssClass))
            output.Attributes.SetAttribute("class", CssClass);

        if (Lazy)
            output.Attributes.SetAttribute("loading", "lazy");
    }

    private string GenerateSrcSet(string src)
    {
        // Parse breakpoints or use defaults
        var breakpoints = new[] { 320, 640, 768, 1024, 1280, 1920 };
        if (!string.IsNullOrWhiteSpace(Breakpoints))
        {
            breakpoints = [.. Breakpoints.Split(',')
                .Select(b => int.TryParse(b.Trim(), out var val) ? val : 0)
                .Where(b => b > 0)];
        }

        // Generate srcset entries
        // Note: This assumes responsive images are pre-generated with naming convention: image-320w.jpg, image-640w.jpg, etc.
        // In a real implementation, you'd integrate with an image processing pipeline or CDN
        var srcParts = src.Split('.');
        if (srcParts.Length < 2)
            return src; // Can't generate srcset without extension

        var extension = srcParts[^1];
        var basePath = string.Join(".", srcParts.Take(srcParts.Length - 1));

        var srcsetEntries = breakpoints
            .Select(w => $"{basePath}-{w}w.{extension} {w}w")
            .ToArray();

        return string.Join(", ", srcsetEntries);
    }

    private string GetWebPPath(string src)
    {
        // Convert path to WebP version
        // Assumes WebP images are pre-generated with .webp extension
        var lastDot = src.LastIndexOf('.');
        if (lastDot > 0)
        {
            return src.Substring(0, lastDot) + ".webp";
        }
        return src + ".webp";
    }
}

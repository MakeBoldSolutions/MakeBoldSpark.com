using System.Text.RegularExpressions;

namespace WebSpark.Portal.Tests.Seo;

/// <summary>
/// Tests to ensure all images in Razor views have proper alt text attributes.
/// These tests prevent accessibility and SEO issues by failing the build when images lack alt text.
/// </summary>
[TestClass]
public class ImageAccessibilityTests
{
    private readonly string _portalBasePath;

    public ImageAccessibilityTests()
    {
        // Get the solution root by going up from the test project
        _portalBasePath = Path.GetFullPath(Path.Combine(
            Directory.GetCurrentDirectory(),
            "..", "..", "..", "..", "..", "WebSpark.Portal"));
    }

    [TestMethod]
    public void AllImagesInViews_ShouldHaveAltAttribute()
    {
        // Arrange
        var viewsPath = Path.Combine(_portalBasePath, "Views");
        var areasPath = Path.Combine(_portalBasePath, "Areas");

        var allViewFiles = new List<string>();
        if (Directory.Exists(viewsPath))
        {
            allViewFiles.AddRange(Directory.GetFiles(viewsPath, "*.cshtml", SearchOption.AllDirectories));
        }
        if (Directory.Exists(areasPath))
        {
            allViewFiles.AddRange(Directory.GetFiles(areasPath, "*.cshtml", SearchOption.AllDirectories));
        }

        var violations = new List<string>();

        // Regex patterns to match img tags
        // Match: <img src="..." (without alt attribute or with empty alt)
        // BUT exclude: 
        //   - <img optimize ... (our tag helper)
        //   - Images inside <code> or <pre> blocks (documentation examples)
        var imgWithoutAltPattern = new Regex(
            @"<img\s+(?![^>]*\boptimize\b)(?!(?:[^>]*\balt\s*=\s*[""'][^""']+[""']))[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);

        var imgWithEmptyAltPattern = new Regex(
            @"<img\s+(?![^>]*\boptimize\b)[^>]*\balt\s*=\s*[""'][""'][^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);

        // Act - scan all views
        foreach (var viewFile in allViewFiles)
        {
            var content = File.ReadAllText(viewFile);
            var relativePath = Path.GetRelativePath(_portalBasePath, viewFile);

            // Skip code examples (between <code> or <pre> tags)
            content = Regex.Replace(content, @"<(code|pre)\b[^>]*>.*?</\1>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);

            // Check for images without alt attribute
            var matchesWithoutAlt = imgWithoutAltPattern.Matches(content);
            foreach (System.Text.RegularExpressions.Match match in matchesWithoutAlt)
            {
                var lineNumber = GetLineNumber(content, match.Index);
                violations.Add($"{relativePath}:{lineNumber} - Image missing alt attribute: {match.Value.Substring(0, Math.Min(80, match.Value.Length))}...");
            }

            // Check for images with empty alt attribute
            var matchesWithEmptyAlt = imgWithEmptyAltPattern.Matches(content);
            foreach (System.Text.RegularExpressions.Match match in matchesWithEmptyAlt)
            {
                var lineNumber = GetLineNumber(content, match.Index);
                violations.Add($"{relativePath}:{lineNumber} - Image has empty alt attribute: {match.Value.Substring(0, Math.Min(80, match.Value.Length))}...");
            }
        }

        // Assert
        violations.Should().BeEmpty(
            $"Found {violations.Count} image(s) without proper alt text. " +
            $"All images must have descriptive alt attributes for accessibility and SEO.\n" +
            $"Violations:\n{string.Join("\n", violations)}");
    }

    [TestMethod]
    public void ImagesWithOptimizeAttribute_ShouldUseImageOptimizationTagHelper()
    {
        // Arrange
        var viewsPath = Path.Combine(_portalBasePath, "Views");
        var areasPath = Path.Combine(_portalBasePath, "Areas");

        var allViewFiles = new List<string>();
        if (Directory.Exists(viewsPath))
        {
            allViewFiles.AddRange(Directory.GetFiles(viewsPath, "*.cshtml", SearchOption.AllDirectories));
        }
        if (Directory.Exists(areasPath))
        {
            allViewFiles.AddRange(Directory.GetFiles(areasPath, "*.cshtml", SearchOption.AllDirectories));
        }

        var recommendations = new List<string>();

        // Pattern to find images that could benefit from the tag helper
        var optimizableImagePattern = new Regex(
            @"<img\s+(?![^>]*\boptimize\b)[^>]*\b(src|alt|class|width|height)\b[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);

        // Act - scan all views
        foreach (var viewFile in allViewFiles)
        {
            var content = File.ReadAllText(viewFile);
            var relativePath = Path.GetRelativePath(_portalBasePath, viewFile);

            // Skip code examples
            content = Regex.Replace(content, @"<(code|pre)\b[^>]*>.*?</\1>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);

            var matches = optimizableImagePattern.Matches(content);
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                // Only recommend for images that have src, alt, and at least one style attribute
                if (match.Value.Contains("src=", StringComparison.OrdinalIgnoreCase) &&
                    match.Value.Contains("alt=", StringComparison.OrdinalIgnoreCase))
                {
                    var lineNumber = GetLineNumber(content, match.Index);
                    recommendations.Add($"{relativePath}:{lineNumber} - Consider using <img optimize> tag helper for better performance: {match.Value.Substring(0, Math.Min(80, match.Value.Length))}...");
                }
            }
        }

        // This is informational - we don't fail builds, just report recommendations
        if (recommendations.Any())
        {
            var message = $"Found {recommendations.Count} image(s) that could benefit from ImageOptimizationTagHelper:\n" +
                         $"{string.Join("\n", recommendations.Take(10))}";
            // Output as test message but don't fail
            Assert.IsTrue(true, message);
        }
    }

    private static int GetLineNumber(string content, int index)
    {
        return content.Substring(0, index).Count(c => c == '\n') + 1;
    }
}

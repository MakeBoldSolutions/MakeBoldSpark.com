using System.Net;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MakeBoldSpark.Api.Tests.Features.PublicSite;

[TestClass]
public sealed class PublicSiteTests
{
    private static MakeBoldSparkWebApplicationFactory _factory = null!;
    private static HttpClient _client = null!;

    [ClassInitialize]
    public static async Task Start(TestContext _)
    {
        _factory = new MakeBoldSparkWebApplicationFactory();
        await _factory.InitializeAsync();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    [ClassCleanup]
    public static async Task Stop()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [TestMethod]
    [DataRow("/ecosystem.html", "/")]
    [DataRow("/vision.html", "/about/")]
    [DataRow("/systems", "/")]
    [DataRow("/systems/", "/")]
    [DataRow("/systems/index.html", "/")]
    [DataRow("/Systems/DevSpark/", "https://dev.makeboldspark.com/")]
    [DataRow("/systems/apitestspark/", "https://demo.makeboldspark.com/api-test-spark/host-api")]
    [DataRow("/insights/webspark/", "/insights/")]
    [DataRow("/GitHubSpark", "https://github-stats.makeboldspark.com/")]
    public async Task OldAddress_GoesToItsReplacement(string old, string expected)
    {
        using var response = await _client.GetAsync(old);

        Assert.AreEqual(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.AreEqual(expected, response.Headers.Location?.OriginalString);
    }

    [TestMethod]
    [DataRow("/")]
    [DataRow("/about/")]
    [DataRow("/insights/")]
    [DataRow("/insights/devspark/spec-driven-development-harness/")]
    [DataRow("/Identity/Account/Login")]
    [DataRow("/TriviaSpark")]
    public async Task EveryLocalLinkOnAPublicPage_Works(string page)
    {
        var html = await _client.GetStringAsync(page);
        var links = Regex.Matches(html, "<a\\b[^>]*?\\bhref=\"(?<href>/[^/\"#][^\"]*|/)\"")
            .Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value)).Distinct().ToList();

        Assert.IsNotEmpty(links);
        foreach (var link in links)
        {
            using var response = await _client.GetAsync(link);
            Assert.IsTrue((int)response.StatusCode < 400, $"{page} links to {link}, which answered {(int)response.StatusCode}.");
        }
    }

    [TestMethod]
    [DataRow("/")]
    [DataRow("/about/")]
    [DataRow("/insights/devspark/spec-driven-development-harness/")]
    [DataRow("/Identity/Account/Login")]
    [DataRow("/TriviaSpark")]
    [DataRow("/TriviaSpark/JShowMain")]
    public async Task EveryLocalStyleScriptAndIcon_Loads(string page)
    {
        var html = await _client.GetStringAsync(page);
        var files = Regex.Matches(html, "<(?:link\\b[^>]*?\\bhref|script\\b[^>]*?\\bsrc)=\"(?<file>/[^/\"][^\"]*\\.(?:css|js|svg|ico|png|webmanifest)(?:\\?[^\"]*)?)\"")
            .Select(match => WebUtility.HtmlDecode(match.Groups["file"].Value)).Distinct().ToList();

        Assert.IsNotEmpty(files);
        foreach (var file in files)
        {
            using var response = await _client.GetAsync(file);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{page} needs {file}.");
        }
    }

    [TestMethod]
    [DataRow("/")]
    [DataRow("/about/")]
    [DataRow("/insights/")]
    [DataRow("/subsites.json")]
    [DataRow("/spark-bar.js")]
    [DataRow("/Identity/Account/Login")]
    [DataRow("/Identity/Account/Register")]
    [DataRow("/TriviaSpark")]
    [DataRow("/TriviaSpark/JShowMain")]
    public async Task RetiredWebSparkName_IsNotShown(string page)
    {
        var content = await _client.GetStringAsync(page);

        // File names such as webspark.min.css are not text that a visitor reads.
        var shown = Regex.Replace(content, "(?:src|href)=\"[^\"]*\"", "");
        var match = Regex.Match(shown, ".{0,60}web ?spark.{0,40}", RegexOptions.IgnoreCase);
        Assert.IsFalse(match.Success, $"{page} still shows the retired name: {match.Value}");
    }
}

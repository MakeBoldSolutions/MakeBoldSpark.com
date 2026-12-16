using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Features.Llm;
using MakeBoldSpark.Core.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WebSpark.UserIdentity.Data;

namespace WebSpark.Portal.Tests.Security;

[TestClass]
public sealed class ModuleBoundaryTests
{
    [TestMethod]
    public async Task RealAdminCookie_OpensManagementAndRequiresCsrfForApiWrites_WithoutReplacingJwt()
    {
        using var connection = new SqliteConnection("Data Source=:memory:"); connection.Open();
        using var prompts = new SqliteConnection("Data Source=:memory:"); prompts.Open();
        var websites = new Mock<IWebsiteService>(); websites.Setup(service => service.Get()).Returns([]);
        websites.Setup(service => service.GetAsync(1)).ReturnsAsync(new MakeBoldSpark.Core.Models.WebsiteModel { Id = 1, Name = "Synthetic" });
        websites.Setup(service => service.Delete(1)).Returns(true);
        using var factory = new PortalWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<WebSparkUserContext>>();
            services.AddDbContext<WebSparkUserContext>(options => options.UseSqlite(connection));
            services.RemoveAll<IWebsiteService>(); services.AddScoped(_ => websites.Object);
            services.RemoveAll<DbContextOptions<PromptSpark.Domain.Data.GPTDbContext>>();
            services.AddDbContext<PromptSpark.Domain.Data.GPTDbContext>(options => options.UseSqlite(prompts));
        }));
        using (var scope = factory.Services.CreateScope()) scope.ServiceProvider.GetRequiredService<WebSparkUserContext>().Database.EnsureCreated();
        using (var scope = factory.Services.CreateScope()) scope.ServiceProvider.GetRequiredService<PromptSpark.Domain.Data.GPTDbContext>().Database.EnsureCreated();
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        using (var anonymous = await client.GetAsync("/Admin/RoleManager")) anonymous.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "synthetic-admin"), new Claim(ClaimTypes.Name, "Synthetic"), new Claim(ClaimTypes.Role, "Admin")], IdentityConstants.ApplicationScheme);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), new AuthenticationProperties
            { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1) }, IdentityConstants.ApplicationScheme);
        client.DefaultRequestHeaders.Add("Cookie", options.Cookie.Name + "=" + options.TicketDataFormat.Protect(ticket));
        foreach (var path in new[] { "/PromptSpark", "/PromptSpark/Definitions", "/PromptSpark/DefinitionTypes", "/PromptSpark/UserPrompts", "/PromptSpark/Responses", "/PromptSpark/Workflow", "/PromptSpark/Workflow/Chat?fileName=chatassistant.json", "/PromptSpark/Workflow/Flowchart?fileName=chatassistant.json", "/PromptSpark/Workflow/GetWorkflowData?fileName=chatassistant.json", "/PromptSpark/Definitions/Refresh/1", "/PromptSpark/DefinitionTypes/Refresh/sample", "/DefinitionTypes/Refresh/sample", "/PromptSpark/UserPrompts/Refresh/1", "/PromptSpark/ChatCompletion", "/PromptSpark/EnhancedChat", "/PromptSpark/Workflow/Details?fileName=chatassistant.json", "/PromptSpark/Workflow/Tree?fileName=chatassistant.json" })
        {
            using var page = await client.GetAsync(path);
            page.StatusCode.Should().Be(HttpStatusCode.OK, "PromptSpark route {0} must render in the real host", path);
        }
        using (var missing = await client.GetAsync("/PromptSpark/Workflow/Chat?fileName=missing.json")) missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using (var formerChat = await client.GetAsync("/PromptSpark/Home/Chat")) formerChat.Headers.Location!.OriginalString.Should().Be("/PromptSpark/Workflow");
        foreach (var path in new[] { "/PromptSpark/DefinitionTypes/Refresh/sample", "/DefinitionTypes/Refresh/sample", "/PromptSpark/Definitions/Refresh/1", "/PromptSpark/UserPrompts/Refresh/1" })
        {
            using var refresh = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string, string>()));
            refresh.StatusCode.Should().Be(HttpStatusCode.BadRequest, "model refresh at {0} requires a CSRF token", path);
        }
        using (var api = await client.GetAsync("/api/webcms/websites")) api.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var jwtOnly = await client.GetAsync("/api/admin/health/deep")) jwtOnly.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using (var withoutCsrf = await client.DeleteAsync("/api/webcms/websites/1")) withoutCsrf.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using (var chatWithoutCsrf = await client.PostAsync("/PromptSpark/EnhancedChat/SendMessage",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Message"] = "Synthetic" })))
            chatWithoutCsrf.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var screen = await client.GetAsync("/Admin/RoleManager"); screen.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await screen.Content.ReadAsStringAsync();
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        token.Should().NotBeEmpty();
        client.DefaultRequestHeaders.Add("RequestVerificationToken", WebUtility.HtmlDecode(token));
        using (var withCsrf = await client.DeleteAsync("/api/webcms/websites/1")) withCsrf.StatusCode.Should().Be(HttpStatusCode.OK);
        websites.Verify(service => service.Delete(1), Times.Once);
        var schemes = factory.Services.GetRequiredService<IAuthenticationSchemeProvider>();
        (await schemes.GetDefaultAuthenticateSchemeAsync())!.Name.Should().Be("Bearer");
        using var assets = await client.GetAsync("/portal/css/workflow-explorer.css"); assets.StatusCode.Should().Be(HttpStatusCode.OK);
        using var redirect = await client.GetAsync("/DocSparkViewer?q=weather");
        redirect.StatusCode.Should().Be(HttpStatusCode.PermanentRedirect);
        redirect.Headers.Location!.AbsoluteUri.Should().Be("https://demo.makeboldspark.com/DocSparkViewer?q=weather");
    }

    /// <summary>These sites moved from WebSpark; uses the shipped settings so a missing address fails here.</summary>
    [TestMethod]
    [DataRow("https://bootstrap.makeboldspark.com", true)]
    [DataRow("https://sharesmallbiz.com", true)]
    [DataRow("https://www.sharesmallbiz.com", true)]
    [DataRow("https://unknown.example", false)]
    public async Task MigratedSites_CanUseChatFromTheBrowser(string origin, bool allowed)
    {
        using var factory = new PortalWebApplicationFactory().WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("Origin", origin);
        using var negotiate = await client.PostAsync("/chatHub/negotiate?negotiateVersion=1", null);
        negotiate.Headers.TryGetValues("Access-Control-Allow-Origin", out var granted);
        (granted?.Single() == origin).Should().Be(allowed);
        using var weather = await client.GetAsync("/api/async-demo/weather/with-timeout?location=%20");
        weather.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        weather.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("*");
    }

    [TestMethod]
    public void OperatorToken_HasOnlyTheLlmScopeAndAnExplicitLifetime()
    {
        var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Jwt:SigningKey"] = "synthetic-signing-key-at-least-32-characters", ["Jwt:Audience"] = "offline-api" }).Build();
        var now = DateTimeOffset.UtcNow;
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(IntegrationToken.Create(configuration, "demo", 60, now));
        token.Claims.Should().Contain(claim => claim.Type == "scope" && claim.Value == "llm.invoke");
        token.Claims.Should().NotContain(claim => claim.Type.Contains("role", StringComparison.OrdinalIgnoreCase));
        token.ValidTo.Should().BeCloseTo(now.AddHours(1).UtcDateTime, TimeSpan.FromSeconds(1));
    }
}

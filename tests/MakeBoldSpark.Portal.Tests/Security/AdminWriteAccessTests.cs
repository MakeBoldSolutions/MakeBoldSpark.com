using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using TriviaSpark.JShow.Service;
using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;
using WebSpark.Portal.Areas.RecipeSpark.Services;
using WebSpark.Portal.Utilities;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;
using WebSpark.UserIdentity.Data;

namespace WebSpark.Portal.Tests.Security;

/// <summary>
/// Website, menu and recipe writes, blog and trivia management screens, and the Admin area require the Admin role.
/// Requests run through the real pipeline; data services are mocked and the user database is in memory.
/// </summary>
[TestClass]
public class AdminWriteAccessTests
{
    private readonly Mock<IWebsiteService> _websites = new();
    private readonly Mock<IMenuService> _menus = new();
    private readonly Mock<IRecipeService> _recipes = new();
    private readonly Mock<IJShowService> _trivia = new();
    private SqliteConnection _userDb = null!;
    private WebApplicationFactory<Program> _factory = null!;

    [TestInitialize]
    public void Setup()
    {
        _userDb = new SqliteConnection("DataSource=:memory:");
        _userDb.Open();
        _websites.Setup(s => s.GetAsync(It.IsAny<int>())).ReturnsAsync(new WebsiteModel { Id = 1, Name = "Test" });
        _trivia.Setup(s => s.GetJShowsAsync()).ReturnsAsync([]);
        _websites.Setup(s => s.Delete(It.IsAny<int>())).Returns(true);

        _factory = new WebSpark.Portal.Tests.PortalWebApplicationFactory().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IWebsiteService>();
            services.RemoveAll<IMenuService>();
            services.RemoveAll<IRecipeService>();
            services.AddScoped(_ => _websites.Object);
            services.AddScoped(_ => _menus.Object);
            services.AddScoped(_ => _recipes.Object);
            services.AddScoped<WebSpark.Portal.Filters.CookieApiAntiforgeryFilter>();
            services.RemoveAll<IJShowService>();
            services.AddScoped(_ => _trivia.Object);

            services.RemoveAll<DbContextOptions<WebSparkUserContext>>();
            services.AddDbContext<WebSparkUserContext>(o => o.UseSqlite(_userDb));

            // The cleanup service would otherwise open the configured recipe chat database.
            foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationType == typeof(SessionCleanupService)).ToList())
                services.Remove(d);

            // Authenticate the cookie policy from a synthetic header while retaining real cookie challenges.
            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, HeaderAuthHandler>(HeaderAuthHandler.Name, _ => { });
            services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = HeaderAuthHandler.Name);
            services.PostConfigure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>("Bearer", options => options.ForwardAuthenticate = HeaderAuthHandler.Name);
            services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options => options.ForwardAuthenticate = HeaderAuthHandler.Name);
            services.AddAuthorization(options =>
            {
                options.AddPolicy(WebSpark.Portal.WebSparkModules.ManagementPolicy, policy => policy
                    .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme).RequireAuthenticatedUser().RequireRole("Admin"));
                options.AddPolicy(WebSpark.Portal.WebSparkModules.ApiManagementPolicy, policy => policy
                    .AddAuthenticationSchemes(HeaderAuthHandler.Name).RequireAuthenticatedUser().RequireRole("Admin"));
            });
        }));

        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<WebSparkUserContext>().Database.EnsureCreated();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _factory.Dispose();
        _userDb.Dispose();
    }

    public static IEnumerable<object[]> ApiWrites =>
    [
        ["POST", "/api/webcms/websites"],
        ["PUT", "/api/webcms/websites/1"],
        ["DELETE", "/api/webcms/websites/1"],
        ["POST", "/api/webcms/menus"],
        ["PUT", "/api/webcms/menus/1"],
        ["DELETE", "/api/webcms/menus/1"],
        ["PUT", "/api/webcms/menus/bulk-update-order"],
        ["POST", "/api/recipespark/recipes"],
        ["PUT", "/api/recipespark/recipes/1"],
        ["DELETE", "/api/recipespark/recipes/1"],
        ["POST", "/api/recipespark/categories"],
        ["PUT", "/api/recipespark/categories/1"],
        ["DELETE", "/api/recipespark/categories/1"],
    ];

    [TestMethod]
    [DynamicData(nameof(ApiWrites))]
    public async Task ApiWrite_Anonymous_Returns401(string method, string path)
    {
        using var response = await SendAsync(method, path, role: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        AssertNothingWasCalled();
    }

    [TestMethod]
    [DynamicData(nameof(ApiWrites))]
    public async Task ApiWrite_SignedInWithoutAdminRole_Returns403(string method, string path)
    {
        using var response = await SendAsync(method, path, role: "Member");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        AssertNothingWasCalled();
    }

    [TestMethod]
    public async Task ApiWrite_Admin_Succeeds()
    {
        using var response = await SendAsync("DELETE", "/api/webcms/websites/1", AdminAccess.Role);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _websites.Verify(s => s.Delete(1), Times.Once);
    }

    [TestMethod]
    [DataRow("/api/webcms/websites")]
    [DataRow("/api/webcms/websites/1")]
    [DataRow("/api/webcms/websites/1/menu-hierarchy")]
    [DataRow("/api/webcms/menus")]
    [DataRow("/api/recipespark/recipes")]
    [DataRow("/api/recipespark/categories")]
    public async Task LegacyManagementApiRead_Anonymous_IsProtected(string path)
    {
        _websites.Setup(s => s.Get()).Returns([]);
        _menus.Setup(s => s.GetAllMenuItems()).Returns([]);
        _recipes.Setup(s => s.Get()).Returns([]);
        _recipes.Setup(s => s.GetRecipeCategoryList()).Returns([]);

        using var response = await SendAsync("GET", path, role: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [TestMethod]
    [DataRow("GET", "/admin/rolemanager")]
    [DataRow("POST", "/admin/rolemanager/addrole")]
    [DataRow("GET", "/admin/userroles")]
    [DataRow("POST", "/admin/userroles/manage")]
    [DataRow("GET", "/triviaspark/jshowadmin")]
    [DataRow("POST", "/triviaspark/jshowadmin/deletequestion/1")]
    [DataRow("GET", "/triviaspark/jshowjson")]
    [DataRow("POST", "/triviaspark/jshowjson")]
    [DataRow("GET", "/triviaspark/jshowquestion")]
    [DataRow("POST", "/triviaspark/jshowquestion/delete/1")]
    [DataRow("GET", "/webcms/author")]
    [DataRow("POST", "/webcms/author/delete/1")]
    [DataRow("POST", "/webcms/blog/edit")]
    [DataRow("POST", "/webcms/category/delete/1")]
    [DataRow("POST", "/webcms/post/delete/1")]
    public async Task AdminScreens_RejectEveryoneButAdmins(string method, string path)
    {
        using var anonymous = await SendAsync(method, path, role: null);
        using var member = await SendAsync(method, path, role: "Member");

        anonymous.StatusCode.Should().Be(HttpStatusCode.Redirect);
        anonymous.Headers.Location!.ToString().Should().Contain("/Account/Login");
        member.StatusCode.Should().Be(HttpStatusCode.Redirect);
        member.Headers.Location!.ToString().Should().Contain("/Account/AccessDenied");
    }

    [TestMethod]
    [DataRow("GET")]
    [DataRow("POST")]
    public async Task AiRecipeForm_Anonymous_RedirectsToLogin(string method)
    {
        using var response = await SendAsync(method, "/recipespark/home/momcreate", role: null);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/Account/Login");
        AssertNothingWasCalled();
    }

    [TestMethod]
    public async Task AiRecipeForm_OrdinaryMember_CannotCreateSharedRecipes()
    {
        _recipes.Setup(s => s.GetRecipeCategoryListAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        using var response = await SendAsync("GET", "/recipespark/home/momcreate", role: "Member");

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Contain("/Account/AccessDenied");
    }

    [TestMethod]
    public async Task AdminArea_AllowsAdmin()
    {
        using var response = await SendAsync("GET", "/admin/rolemanager", AdminAccess.Role);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    [DataRow("/triviaspark")]
    [DataRow("/triviaspark/jshowmain")]
    public async Task TriviaPlayPages_Anonymous_StayPublic(string path)
    {
        using var response = await SendAsync("GET", path, role: null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestMethod]
    [DataRow(typeof(WebSpark.Portal.Areas.TriviaSpark.Controllers.JShowAdminController))]
    [DataRow(typeof(WebSpark.Portal.Areas.TriviaSpark.Controllers.JShowJsonController))]
    [DataRow(typeof(WebSpark.Portal.Areas.TriviaSpark.Controllers.JShowQuestionController))]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.AuthorController))]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.BlogController))]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.CategoryController))]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.PostController))]
    public void ManagementController_RequiresAdminThroughout(Type controller)
    {
        controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false).Should().Contain(a => a.Roles == AdminAccess.Role);
        controller.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Should().BeEmpty();
        controller.GetMethods().Should().OnlyContain(m => !m.GetCustomAttributes<AllowAnonymousAttribute>().Any());
    }

    /// <summary>Catches new write actions added to these controllers without the Admin requirement.</summary>
    [TestMethod]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.Api.WebCMSApiController), 7)]
    [DataRow(typeof(WebSpark.Portal.Areas.RecipeSpark.Controllers.Api.RecipeSparkApiController), 6)]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.WebsiteController), 3)]
    [DataRow(typeof(WebSpark.Portal.Areas.WebCMS.Controllers.MenuController), 3)]
    [DataRow(typeof(WebSpark.Portal.Areas.RecipeSpark.Controllers.HomeController), 3)]
    [DataRow(typeof(WebSpark.Portal.Areas.RecipeSpark.Controllers.RecipeCategoryController), 3)]
    [DataRow(typeof(WebSpark.Portal.Areas.RecipeSpark.Controllers.RecipeImageController), 3)]
    public void EveryWriteAction_RequiresAdmin(Type controller, int expectedWrites)
    {
        controller.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Should().BeEmpty();

        var writes = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any(a => a.HttpMethods.Any(v => v != "GET")))
            .Where(m => m.Name != "MomCreate") // AI recipe form: any signed-in user
            .ToList();

        writes.Should().HaveCount(expectedWrites);
        writes.Should().OnlyContain(m =>
            m.GetCustomAttributes<AuthorizeAttribute>().Any(a => a.Roles == AdminAccess.Role)
            && !m.GetCustomAttributes<AllowAnonymousAttribute>().Any());
    }

    [TestMethod]
    public async Task GrantAdmin_CreatesRoleAndAssignsIt_OnlyForExistingAccounts()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<WebSparkUser>>();
            var created = await users.CreateAsync(new WebSparkUser
            {
                UserName = "owner@example.com", Email = "owner@example.com", FirstName = "Test", LastName = "Owner"
            });
            created.Succeeded.Should().BeTrue(string.Join(", ", created.Errors.Select(e => e.Description)));
        }

        (await AdminAccess.GrantAsync(_factory.Services, null, TextWriter.Null)).Should().Be(1);
        (await AdminAccess.GrantAsync(_factory.Services, "nobody@example.com", TextWriter.Null)).Should().Be(1);
        (await AdminAccess.GrantAsync(_factory.Services, "owner@example.com", TextWriter.Null)).Should().Be(0);
        // Safe to repeat
        (await AdminAccess.GrantAsync(_factory.Services, "owner@example.com", TextWriter.Null)).Should().Be(0);

        using var check = _factory.Services.CreateScope();
        var admins = await check.ServiceProvider.GetRequiredService<UserManager<WebSparkUser>>().GetUsersInRoleAsync(AdminAccess.Role);
        admins.Select(a => a.Email).Should().Equal("owner@example.com");
    }

    private async Task<HttpResponseMessage> SendAsync(string method, string path, string? role)
    {
        var client = _factory.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT") request.Content = JsonContent.Create(new { });
        if (role is not null) request.Headers.Add(HeaderAuthHandler.Header, role);
        return await client.SendAsync(request);
    }

    private void AssertNothingWasCalled()
    {
        _websites.Invocations.Should().BeEmpty();
        _menus.Invocations.Should().BeEmpty();
        _recipes.Invocations.Should().BeEmpty();
    }

    private sealed class HeaderAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "TestHeader";
        public const string Header = "X-Test-Role";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(Header, out var role))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "test"), new Claim(ClaimTypes.Name, "test"), new Claim(ClaimTypes.Role, role.ToString())], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}

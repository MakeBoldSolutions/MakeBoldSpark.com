using System.Text.Json;
using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;
using MakeBoldSpark.Core.Providers;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Providers;
using MakeBoldSpark.RecipeCookbook;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.PromptSparkChat;
using PromptSpark.Domain.Service;
using TriviaSpark.Domain.Entities;
using TriviaSpark.Domain.OpenTriviaDb;
using TriviaSpark.Domain.Services;
using TriviaSpark.JShow.Data;
using TriviaSpark.JShow.Models;
using TriviaSpark.JShow.Service;
using WebSpark.HttpClientUtility;
using WebSpark.HttpClientUtility.MemoryCache;
using WebSpark.HttpClientUtility.StringConverter;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Services;
using WebSpark.Portal.Authentication;
using WebSpark.Portal.Services;
using WebSpark.Portal.Services.Seo;

namespace WebSpark.Portal;

/// <summary>Registers the migrated application modules inside the existing ApiSpark host.</summary>
public static class WebSparkModules
{
    public const string ManagementPolicy = "WebSparkManagement";
    public const string ApiManagementPolicy = "WebSparkApiManagement";
    public const string AccountPolicy = "WebSparkAccount";
    /// <summary>Lets everyone in, while still recognizing a signed-in administrator.</summary>
    public const string PublicPolicy = "WebSparkPublic";
    public const string PublicReadCorsPolicy = "WebSparkPublicRead";
    public const string PublicChatCorsPolicy = "WebSparkPublicChat";

    public static IServiceCollection AddWebSparkModules(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddDistributedMemoryCache();
        services.AddHybridCache();
        services.AddSession(options => { options.Cookie.HttpOnly = true; options.IdleTimeout = TimeSpan.FromMinutes(30); });
        services.AddHttpClientUtility(options => { options.EnableCaching = true; options.UseNewtonsoftJson = true; });
        services.TryAddSingleton<IMemoryCacheManager, MemoryCacheManager>();
        services.TryAddSingleton<IStringConverter, NewtonsoftJsonStringConverter>();

        var dataRoot = Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuration["WebSpark:DataRoot"] ?? Path.Combine("Data", "WebSpark")));
        string Connection(string name, string file) => configuration.GetConnectionString(name) ?? $"Data Source={Path.Combine(dataRoot, file)}";
        services.AddDbContext<WebSparkUserContext>(options => options.UseSqlite(Connection("WebSparkIdentity", "identity.db")));
        services.AddDbContext<GPTDbContext>(options => options.UseSqlite(Connection("PromptSpark", "prompts.db")));
        services.AddDbContext<TriviaSparkDbContext>(options => options.UseSqlite(Connection("TriviaSpark", "trivia.db")));
        services.AddDbContext<JShowDbContext>(options => options.UseSqlite(Connection("JShow", "jshow.db")));
        services.AddDbContext<RecipeChatContext>(options => options.UseSqlite(Connection("RecipeChat", "recipe-chat.db"), sqlite => sqlite.MigrationsAssembly("WebSpark.Portal")));

        // AddIdentity would replace the API's default JWT scheme. Register only the named cookies.
        services.AddIdentityCore<WebSparkUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<WebSparkUserContext>()
            .AddSignInManager().AddDefaultTokenProviders().AddUserManager<ApplicationUserManager>();
        services.AddAuthentication().AddIdentityCookies(cookies => cookies.ApplicationCookie?.Configure(options =>
        {
            options.LoginPath = "/Identity/Account/Login";
            options.AccessDeniedPath = "/Identity/Account/AccessDenied";
            options.Cookie.Name = "MakeBoldSpark.Identity";
            options.Cookie.HttpOnly = true;
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 401;
                else context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 403;
                else context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        }));
        services.AddAuthentication().AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, RecipeChatAuthenticationHandler>(RecipeChatAuthenticationHandler.Scheme, _ => { });
        services.AddAuthorization(options =>
        {
            options.AddPolicy(ManagementPolicy, policy => policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme).RequireAuthenticatedUser().RequireRole("Admin"));
            options.AddPolicy(ApiManagementPolicy, policy => policy.AddAuthenticationSchemes("Bearer", IdentityConstants.ApplicationScheme).RequireAuthenticatedUser().RequireRole("Admin"));
            // Always succeeds: a missing, expired or invalid credential is treated as anonymous.
            options.AddPolicy(PublicPolicy, policy => policy.AddAuthenticationSchemes("Bearer", IdentityConstants.ApplicationScheme).RequireAssertion(_ => true));
            options.AddPolicy(AccountPolicy, policy => policy.AddAuthenticationSchemes(IdentityConstants.ApplicationScheme).RequireAuthenticatedUser());
            options.AddPolicy(RecipeChatAuthenticationHandler.Policy, policy => policy.AddAuthenticationSchemes(RecipeChatAuthenticationHandler.Scheme)
                .RequireAuthenticatedUser().RequireAssertion(context => context.User.IsInRole("Admin") || context.User.HasClaim("scope", "recipe-chat.invoke")));
        });
        services.AddCors(options =>
        {
            options.AddPolicy(PublicReadCorsPolicy, policy => policy.AllowAnyOrigin().AllowAnyHeader().WithMethods("GET"));
            options.AddPolicy(PublicChatCorsPolicy, policy => policy
                .WithOrigins(configuration.GetSection("WebSpark:ChatOrigins").Get<string[]>() ?? []).AllowAnyHeader().AllowAnyMethod());
        });
        services.TryAddTransient<IEmailSender, PortalEmailSender>();
        services.AddControllersWithViews(options => options.Conventions.Add(new ManagementConvention()))
            .AddApplicationPart(typeof(WebSparkModules).Assembly);
        services.AddRazorPages(options =>
            {
                options.Conventions.AuthorizeAreaFolder("Identity", "/Account/Manage", AccountPolicy);
                // Every page that can create an account. External sign-in has no provider configured.
                foreach (var page in new[] { "/Account/Register", "/Account/RegisterConfirmation", "/Account/ExternalLogin" })
                    options.Conventions.AddAreaPageApplicationModelConvention("Identity", page,
                        model => model.Filters.Add(new TypeFilterAttribute(typeof(RegistrationFilter))));
            })
            .AddApplicationPart(typeof(WebSparkModules).Assembly);
        services.AddSignalR().AddJsonProtocol(options => options.PayloadSerializerOptions.PropertyNamingPolicy = null);

        services.AddSingleton(new ApplicationStatus(typeof(WebSparkModules).Assembly));
        services.AddSingleton<ChatHistoryStore>();
        services.AddSingleton<IScopeInformation, ScopeInformation>();
        services.AddScoped<IUserPromptService, UserPromptService>();
        services.AddScoped<IGPTDefinitionService, GPTDefinitionService>();
        services.AddScoped<IGPTDefinitionTypeService, GPTDefinitionTypeService>();
        services.AddScoped<IGPTService, OpenAIChatCompletionService>();
        services.AddScoped<IRecipeGPTService, RecipePromptSparkService>();
        services.AddScoped<MomRecipeRequestService>();
        services.AddScoped<IResponseService, ResponseService>();
        services.AddScoped<IWebsiteService, WebsiteProvider>();
        services.AddScoped<IMenuService, MenuProvider>();
        services.AddScoped<IMenuProvider, MenuProvider>();
        services.AddScoped<IRecipeImageService, RecipeImageService>();
        services.AddScoped<RecipeMenuAdapter>();
        services.AddScoped<ICookbook, Cookbook>();
        services.AddScoped<IQuestionSourceAdapter, OpenTriviaDbQuestionSource>();
        services.AddScoped<ITriviaMatchService, TriviaMatchService>();
        services.AddScoped<IBlogProvider, BlogProvider>();
        services.AddScoped<IPostProvider, PostProvider>();
        services.AddScoped<ICategoryProvider, CategoryProvider>();
        services.AddScoped<IAuthorProvider, AuthorProvider>();
        services.AddScoped<MakeBoldSpark.Core.Providers.IStorageProvider, StorageProvider>();
        services.AddScoped<IJShowService>(provider => new JShowService(provider.GetRequiredService<JShowDbContext>(),
            new JShowConfig { JsonOutputFolder = configuration["JShow:JsonOutputFolder"] ?? Path.Combine(dataRoot, "jshow") }));
        services.AddScoped<Areas.RecipeSpark.Services.IChatService, Areas.RecipeSpark.Services.ChatService>();
        services.AddScoped<IRecipeChatLLMService, RecipeChatLLMService>();
        services.AddScoped<HintGenerationService>();
        services.AddHostedService<SessionCleanupService>();
        services.AddScoped<Filters.ApiRequestLoggingFilter>();
        services.AddScoped<Filters.CookieApiAntiforgeryFilter>();
        services.AddSingleton<IMetricsService, NoOpMetricsService>();
        services.AddSingleton<IModelProfileResolver, ModelProfileResolver>();
        services.AddSingleton<IModelChatClientFactory, Services.OpenAI.ModelChatClientFactory>();
        services.AddSingleton(new JsonSerializerOptions { PropertyNameCaseInsensitive = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
        services.Configure<WorkflowOptions>(options => options.DirectoryPath = configuration["Workflow:DirectoryPath"] ?? Path.Combine(dataRoot, "workflows"));
        services.AddSingleton<IWorkflowService, WorkflowService>();
        services.AddSingleton<PromptSpark.Domain.PromptSparkChat.IChatService, PromptSpark.Domain.PromptSparkChat.ChatService>();
        services.AddSingleton<ConversationService>();
        services.AddSingleton<PromptSparkHub>();
        services.AddScoped<ChatHub>();
        services.AddSingleton<ConversationLogService>(provider => new ConversationLogService(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CsvOutputFolder"] = configuration["WebSpark:TelemetryDirectory"] ?? Path.Combine(dataRoot, "telemetry") }).Build(),
            provider.GetRequiredService<ILogger<ConversationLogService>>()));
        services.AddSingleton<IConversationLogService>(provider => provider.GetRequiredService<ConversationLogService>());
        services.AddHostedService(provider => provider.GetRequiredService<ConversationLogService>());
        services.Configure<SeoOptions>(configuration.GetSection("Seo"));
        services.AddSingleton<INavigationMetadataService, NavigationMetadataService>();
        services.AddSingleton<ISitemapService, SitemapService>();
        services.AddScoped<ICanonicalUrlHelper, CanonicalUrlHelper>();
        services.AddScoped<IStructuredDataService, StructuredDataService>();
        services.AddScoped<IPaginationMetadataService, PaginationMetadataService>();
        services.AddSingleton<ISeoAuditLogger, SeoAuditLogger>();
        services.Configure<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>(options =>
        {
            foreach (var limit in new[] { ("RecipeChatSessionPolicy", 10, 60, 0), ("RecipeChatMessagePolicy", 50, 60, 2),
                ("RecipeChatHistoryPolicy", 100, 60, 0), ("RecipeChatHintPolicy", 30, 1, 0), ("ChatCompletionPolicy", 30, 1, 0) })
                options.AddPolicy(limit.Item1, context => System.Threading.RateLimiting.RateLimitPartition.GetSlidingWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new System.Threading.RateLimiting.SlidingWindowRateLimiterOptions
                    { PermitLimit = limit.Item2, Window = TimeSpan.FromMinutes(limit.Item3), SegmentsPerWindow = 4, QueueLimit = limit.Item4 }));
        });
        return services;
    }

    public static WebApplication UseWebSparkModules(this WebApplication app)
    {
        var directory = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<WorkflowOptions>>().Value.DirectoryPath;
        Directory.CreateDirectory(directory);
        foreach (var resource in typeof(WebSparkModules).Assembly.GetManifestResourceNames().Where(name => name.StartsWith("WorkflowSeeds.", StringComparison.Ordinal)))
        {
            var path = Path.Combine(directory, resource["WorkflowSeeds.".Length..]);
            if (File.Exists(path)) continue;
            var temporary = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
            try
            {
                using (var input = typeof(WebSparkModules).Assembly.GetManifestResourceStream(resource)!)
                using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write)) input.CopyTo(output);
                try { File.Move(temporary, path, overwrite: false); }
                catch (IOException) when (File.Exists(path)) { /* Another host seeded it first. */ }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        app.UseSession();
        return app;
    }

    public static WebApplication MapWebSparkModules(this WebApplication app)
    {
        app.MapControllers();
        app.MapRazorPages();
        app.MapControllerRoute("webspark-management", "{area:exists}/{controller=Home}/{action=Index}/{id?}");
        app.MapHub<PromptSparkHub>("/promptSparkHub").RequireAuthorization(ManagementPolicy);
        app.MapHub<ChatHub>("/chatHub").RequireAuthorization(PublicPolicy).RequireCors(PublicChatCorsPolicy);
        if (Uri.TryCreate(app.Configuration["DemoSite:BaseUrl"], UriKind.Absolute, out var demo) &&
            demo.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(demo.UserInfo))
        {
            app.MapGet("/AsyncSpark/{**path}", (HttpContext context, string? path) =>
                Results.Redirect(new Uri(demo, "/AsyncSpark/" + path).AbsoluteUri + context.Request.QueryString, permanent: true, preserveMethod: true));
            app.MapGet("/DocSparkViewer/{**path}", (HttpContext context) =>
                Results.Redirect(new Uri(demo, "/DocSparkViewer").AbsoluteUri + context.Request.QueryString, permanent: true, preserveMethod: true));
        }
        return app;
    }

    private sealed class ManagementConvention : IControllerModelConvention
    {
        public void Apply(ControllerModel controller)
        {
            if (controller.ControllerType.Assembly != typeof(WebSparkModules).Assembly) return;
            if (controller.ControllerType == typeof(Areas.TriviaSpark.Controllers.HomeController) ||
                controller.ControllerType == typeof(Areas.TriviaSpark.Controllers.JShowMainController))
            { controller.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()); return; }
            var policy = controller.ControllerType == typeof(Areas.RecipeSpark.Controllers.api.RecipeChatApiController)
                ? RecipeChatAuthenticationHandler.Policy : controller.ControllerType.IsDefined(typeof(ApiControllerAttribute), inherit: true)
                    ? ApiManagementPolicy : ManagementPolicy;
            // Endpoint middleware runs before MVC filters. Publish the named scheme there too,
            // so legacy [Authorize] attributes cannot accidentally select the API's default JWT scheme.
            foreach (var action in controller.Actions)
            {
                var actionPolicy = action.Attributes.OfType<PublicReadAttribute>().Any() ? PublicPolicy : policy;
                action.Filters.Add(new AuthorizeFilter(actionPolicy));
                foreach (var selector in action.Selectors)
                    selector.EndpointMetadata.Add(new AuthorizeAttribute(actionPolicy));
            }
            if (policy == ApiManagementPolicy)
                controller.Filters.Add(new ServiceFilterAttribute(typeof(Filters.CookieApiAntiforgeryFilter)));
            if (!controller.ControllerType.IsDefined(typeof(ApiControllerAttribute), inherit: true))
                controller.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        }
    }
}

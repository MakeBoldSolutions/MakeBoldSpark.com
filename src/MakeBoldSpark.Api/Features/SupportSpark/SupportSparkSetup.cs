using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>Whether the SupportSpark database opened and migrated. Until then every SupportSpark route answers 503.</summary>
public sealed class SupportSparkState
{
    public bool Ready { get; set; }
}

public static class SupportSparkSetup
{
    public const string MemberRoute = "/api/members/supportspark";
    public const string AdminRoute = "/api/admin/supportspark";
    public const string MemberPolicy = "SupportSparkMember";
    public const string CorsPolicy = "SupportSparkSite";
    public const string AuthLimit = "supportspark-auth";
    public const string MemberLimit = "supportspark-member";
    private const string ProductionOrigin = "https://support.makeboldspark.com";

    public static IServiceCollection AddSupportSpark(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddSingleton<SupportSparkState>();
        services.AddSingleton<SupportSparkSignInLimiter>();
        services.AddScoped<SupportSparkAccounts>();
        services.AddScoped<SupportSparkService>();
        services.AddScoped<SupportSparkAdmin>();
        services.AddDbContext<SupportSparkDbContext>(options => options.UseSqlite(ConnectionString(configuration, environment) ?? "Data Source=:memory:"));

        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, SupportSparkSessionHandler>(SupportSparkSessionHandler.Scheme, null);
        services.AddAuthorization(options => options.AddPolicy(MemberPolicy, policy => policy
            .AddAuthenticationSchemes(SupportSparkSessionHandler.Scheme).RequireAuthenticatedUser()));

        var origins = AllowedOrigins(configuration);
        services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(origins).AllowCredentials()
            .WithMethods("GET", "POST", "PATCH", "DELETE").WithHeaders("Content-Type")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        services.AddRateLimiter(options =>
        {
            // Many people can share one address behind a proxy, so this is generous. SupportSparkSignInLimiter limits guessing.
            options.AddPolicy(AuthLimit, context => PerMinute(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", 120));
            options.AddPolicy(MemberLimit, context => PerMinute(context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown", 600));
        });
        return services;

        static RateLimitPartition<string> PerMinute(string key, int permits) => RateLimitPartition.GetFixedWindowLimiter(key,
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = permits, QueueLimit = 0 });
    }

    public static bool IsSupportSparkRoute(PathString path) => IsMemberRoute(path) || path.StartsWithSegments(AdminRoute);
    public static bool IsMemberRoute(PathString path) => path.StartsWithSegments(MemberRoute);

    /// <summary>
    /// Runs before authentication: refuses requests while SupportSpark is off, and changes that do not come from its site.
    /// It also turns failures into short answers, so nothing a person wrote reaches the logs or an error page.
    /// </summary>
    public static void UseSupportSparkGate(this WebApplication app)
    {
        var origins = AllowedOrigins(app.Configuration);
        app.UseWhen(context => IsSupportSparkRoute(context.Request.Path), branch => branch.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store";
            headers.XContentTypeOptions = "nosniff";
            headers["Cross-Origin-Resource-Policy"] = "same-site";

            if (!context.RequestServices.GetRequiredService<SupportSparkState>().Ready)
            {
                await Refuse(context, StatusCodes.Status503ServiceUnavailable, "SupportSpark accounts are not available right now.");
                return;
            }
            // Sibling sites share the cookie's site, so SameSite alone does not stop them from posting here.
            if (IsMemberRoute(context.Request.Path) && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
                && !origins.Contains(context.Request.Headers.Origin.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                await Refuse(context, StatusCodes.Status403Forbidden, "This request did not come from SupportSpark.");
                return;
            }

            try { await next(context); }
            catch (SupportSparkRefusal refusal) when (!context.Response.HasStarted) { await Refuse(context, refusal.Status, refusal.Message); }
            catch (BadHttpRequestException bad) when (!context.Response.HasStarted) { await Refuse(context, bad.StatusCode, "The request could not be read."); }
            catch (Exception ex) when (ex is not OperationCanceledException && !context.Response.HasStarted)
            {
                context.RequestServices.GetRequiredService<ILogger<SupportSparkState>>().LogError(
                    "SupportSpark request failed ({ExceptionType}); TraceId={TraceId}", ex.GetType().Name, context.TraceIdentifier);
                await Refuse(context, StatusCodes.Status500InternalServerError, "Something went wrong. Please try again.");
            }
        }));

        static Task Refuse(HttpContext context, int status, string message)
        {
            context.Response.StatusCode = status;
            return context.Response.WriteAsJsonAsync(new SupportSparkNotice(message));
        }
    }

    /// <summary>Applies pending migrations to the SupportSpark database only. A failure leaves the rest of ApiSpark running.</summary>
    public static async Task InitializeSupportSparkAsync(this WebApplication app, CancellationToken ct)
    {
        if (!app.Configuration.GetValue<bool>("SupportSpark:Enabled")) return;
        var logger = app.Services.GetRequiredService<ILogger<SupportSparkState>>();
        try
        {
            if (ConnectionString(app.Configuration, app.Environment) is not { } connection)
            {
                logger.LogError("SupportSpark is enabled but ConnectionStrings:SupportSpark is not set. Its routes stay off.");
                return;
            }
            if (Path.GetDirectoryName(new SqliteConnectionStringBuilder(connection).DataSource) is { Length: > 0 } directory)
                Directory.CreateDirectory(directory);
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<SupportSparkDbContext>().Database.MigrateAsync(ct);
            app.Services.GetRequiredService<SupportSparkState>().Ready = true;
            logger.LogInformation("SupportSpark database ready");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SupportSpark database initialization failed. Its routes stay off.");
        }
    }

    /// <summary>A default path is used only in development: in production it would be inside the replaceable app folder.</summary>
    private static string? ConnectionString(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configured = configuration.GetConnectionString("SupportSpark");
        if (string.IsNullOrWhiteSpace(configured))
        {
            if (!environment.IsDevelopment()) return null;
            configured = "Data Source=Data/supportspark.db";
        }
        var builder = new SqliteConnectionStringBuilder(configured) { ForeignKeys = true };
        builder.DataSource = Path.GetFullPath(Path.Combine(environment.ContentRootPath, builder.DataSource));
        return builder.ToString();
    }

    private static string[] AllowedOrigins(IConfiguration configuration)
    {
        var development = configuration.GetSection("SupportSpark:DevelopmentOrigins").Get<string[]>() ?? [];
        foreach (var origin in development)
        {
            if (origin.Contains('*') || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || (uri.Scheme != "http" && uri.Scheme != "https")
                || origin != uri.GetLeftPart(UriPartial.Authority) || !string.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidOperationException("SupportSpark:DevelopmentOrigins must contain explicit HTTP(S) origins without paths or wildcards.");
        }
        return [ProductionOrigin, .. development];
    }
}

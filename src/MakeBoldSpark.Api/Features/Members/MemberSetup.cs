using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.Members;

/// <summary>One app's settings, and whether its database opened and migrated. Until then every one of its routes answers 503.</summary>
public sealed class MemberSite<TContext>(MemberApp app, string[] origins) where TContext : MemberDbContext
{
    public MemberApp App { get; } = app;
    public string[] Origins { get; } = origins;
    public bool Ready { get; set; }
}

public static class MemberSetup
{
    /// <summary>
    /// Adds accounts for one app. Its settings are {Name}:Enabled, {Name}:DevelopmentOrigins and ConnectionStrings:{Name}.
    /// </summary>
    public static IServiceCollection AddMembers<TContext>(this IServiceCollection services, MemberApp app, IConfiguration configuration, IWebHostEnvironment environment)
        where TContext : MemberDbContext
    {
        var origins = AllowedOrigins(app, configuration);
        services.AddSingleton(new MemberSite<TContext>(app, origins));
        services.AddSingleton<MemberSignInLimiter<TContext>>();
        services.AddScoped<MemberAccounts<TContext>>();
        services.AddScoped<MemberAdmin<TContext>>();
        services.AddDbContext<TContext>(options => options.UseSqlite(ConnectionString(app, configuration, environment) ?? "Data Source=:memory:"));

        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, MemberSessionHandler<TContext>>(app.Scheme, null);
        services.AddAuthorization(options => options.AddPolicy(app.Policy, policy => policy
            .AddAuthenticationSchemes(app.Scheme).RequireAuthenticatedUser()));

        services.AddCors(options => options.AddPolicy(app.CorsPolicy, policy => policy
            .WithOrigins(origins).AllowCredentials()
            .WithMethods(app.Methods).WithHeaders("Content-Type")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        services.AddRateLimiter(options =>
        {
            // Many people can share one address behind a proxy, so this is generous. MemberSignInLimiter limits guessing.
            options.AddPolicy(app.AuthLimit, context => PerMinute(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", 120));
            options.AddPolicy(app.MemberLimit, context => PerMinute(context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown", 600));
        });
        return services;

        static RateLimitPartition<string> PerMinute(string key, int permits) => RateLimitPartition.GetFixedWindowLimiter(key,
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = permits, QueueLimit = 0 });
    }

    /// <summary>
    /// Runs before authentication: refuses requests while the app is off, and changes that do not come from its site.
    /// It also turns failures into short answers, so nothing a person wrote reaches the logs or an error page.
    /// </summary>
    public static void UseMemberGate<TContext>(this WebApplication web) where TContext : MemberDbContext
    {
        var site = web.Services.GetRequiredService<MemberSite<TContext>>();
        var app = site.App;
        web.UseWhen(context => app.Owns(context.Request.Path), branch => branch.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store";
            headers.XContentTypeOptions = "nosniff";
            headers["Cross-Origin-Resource-Policy"] = "same-site";

            if (!site.Ready)
            {
                await Refuse(context, StatusCodes.Status503ServiceUnavailable, $"{app.Name} accounts are not available right now.");
                return;
            }
            // Sibling sites share the cookie's site, so SameSite alone does not stop them from posting here.
            if (context.Request.Path.StartsWithSegments(app.MemberRoute) && !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
                && !site.Origins.Contains(context.Request.Headers.Origin.ToString(), StringComparer.OrdinalIgnoreCase))
            {
                await Refuse(context, StatusCodes.Status403Forbidden, $"This request did not come from {app.Name}.");
                return;
            }

            try { await next(context); }
            catch (MemberRefusal refusal) when (!context.Response.HasStarted) { await Refuse(context, refusal.Status, refusal.Message); }
            catch (BadHttpRequestException bad) when (!context.Response.HasStarted) { await Refuse(context, bad.StatusCode, "The request could not be read."); }
            catch (Exception ex) when (ex is not OperationCanceledException && !context.Response.HasStarted)
            {
                context.RequestServices.GetRequiredService<ILogger<MemberSite<TContext>>>().LogError(
                    "{App} request failed ({ExceptionType}); TraceId={TraceId}", app.Name, ex.GetType().Name, context.TraceIdentifier);
                await Refuse(context, StatusCodes.Status500InternalServerError, "Something went wrong. Please try again.");
            }
        }));

        static Task Refuse(HttpContext context, int status, string message)
        {
            context.Response.StatusCode = status;
            return context.Response.WriteAsJsonAsync(new MemberNotice(message));
        }
    }

    /// <summary>Applies pending migrations to this app's database only. A failure leaves the rest of ApiSpark running.</summary>
    public static async Task InitializeMembersAsync<TContext>(this WebApplication web, CancellationToken ct) where TContext : MemberDbContext
    {
        var site = web.Services.GetRequiredService<MemberSite<TContext>>();
        var app = site.App;
        if (!web.Configuration.GetValue<bool>($"{app.Name}:Enabled")) return;
        var logger = web.Services.GetRequiredService<ILogger<MemberSite<TContext>>>();
        try
        {
            if (ConnectionString(app, web.Configuration, web.Environment) is not { } connection)
            {
                logger.LogError("{App} is enabled but its connection string is not set. Its routes stay off.", app.Name);
                return;
            }
            if (Path.GetDirectoryName(new SqliteConnectionStringBuilder(connection).DataSource) is { Length: > 0 } directory)
                Directory.CreateDirectory(directory);
            using var scope = web.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<TContext>().Database.MigrateAsync(ct);
            site.Ready = true;
            logger.LogInformation("{App} database ready", app.Name);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{App} database initialization failed. Its routes stay off.", app.Name);
        }
    }

    /// <summary>A default path is used only in development: in production it would be inside the replaceable app folder.</summary>
    private static string? ConnectionString(MemberApp app, IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configured = configuration.GetConnectionString(app.Name);
        if (string.IsNullOrWhiteSpace(configured))
        {
            if (!environment.IsDevelopment()) return null;
            configured = $"Data Source=Data/{app.Slug}.db";
        }
        var builder = new SqliteConnectionStringBuilder(configured) { ForeignKeys = true };
        builder.DataSource = Path.GetFullPath(Path.Combine(environment.ContentRootPath, builder.DataSource));
        return builder.ToString();
    }

    private static string[] AllowedOrigins(MemberApp app, IConfiguration configuration)
    {
        var development = configuration.GetSection($"{app.Name}:DevelopmentOrigins").Get<string[]>() ?? [];
        foreach (var origin in development)
        {
            if (origin.Contains('*') || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || (uri.Scheme != "http" && uri.Scheme != "https")
                || origin != uri.GetLeftPart(UriPartial.Authority) || !string.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidOperationException($"{app.Name}:DevelopmentOrigins must contain explicit HTTP(S) origins without paths or wildcards.");
        }
        return [app.Origin, .. development];
    }
}

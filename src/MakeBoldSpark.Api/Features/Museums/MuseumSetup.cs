using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.Museums;

public sealed class MuseumState
{
    /// <summary>Whether the museum database opened and migrated. Until then every museum route answers 503.</summary>
    public bool Ready { get; set; }
    /// <summary>Held by the one import that may run at a time.</summary>
    public SemaphoreSlim Importing { get; } = new(1, 1);
}

public static class MuseumSetup
{
    public const string PublicRoute = "/api/public/museums";
    public const string AdminRoute = "/api/admin/museums";
    public const string CorsPolicy = "MuseumsPublic";
    public const string RateLimit = "museums-public";

    public static IServiceCollection AddMuseums(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddSingleton<MuseumState>();
        services.AddScoped<MuseumQueries>();
        services.AddScoped<MuseumImporter>();
        services.AddDbContext<MuseumDbContext>(options => options.UseSqlite(ConnectionString(configuration, environment) ?? "Data Source=:memory:"));
        services.AddHttpClient(MuseumImporter.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
            client.MaxResponseContentBufferSize = MuseumImporter.MaximumBytes; // counted after decompression
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All });

        // Public data without credentials, so any site may read it.
        services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy.AllowAnyOrigin().WithMethods("GET").AllowAnyHeader()));

        // Visitors behind one proxy share an address, so this is generous.
        services.AddRateLimiter(options => options.AddPolicy(RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(1),
                PermitLimit = configuration.GetValue("Museums:RequestsPerMinute", 300),
                QueueLimit = 0,
            })));
        return services;
    }

    public static bool IsMuseumRoute(PathString path) => path.StartsWithSegments(PublicRoute) || path.StartsWithSegments(AdminRoute);

    /// <summary>Where imports read from. It comes only from configuration.</summary>
    public static Uri SourceUrl(IConfiguration configuration) =>
        Uri.TryCreate(configuration["Museums:SourceUrl"], UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps && url.UserInfo.Length == 0
            ? url
            : throw new MuseumImportException(StatusCodes.Status502BadGateway, "Museums:SourceUrl is not an HTTPS address. Nothing changed.");

    /// <summary>Applies pending migrations to the museum database only. A failure leaves the rest of ApiSpark running.</summary>
    public static async Task InitializeMuseumsAsync(this WebApplication app, CancellationToken ct)
    {
        var state = app.Services.GetRequiredService<MuseumState>();
        var logger = app.Services.GetRequiredService<ILogger<MuseumState>>();
        if (ConnectionString(app.Configuration, app.Environment) is not { } connection)
        {
            logger.LogWarning("ConnectionStrings:Museums is not set. The museum routes stay off.");
            return;
        }
        try
        {
            if (Path.GetDirectoryName(new SqliteConnectionStringBuilder(connection).DataSource) is { Length: > 0 } directory)
                Directory.CreateDirectory(directory);
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<MuseumDbContext>().Database.MigrateAsync(ct);
            state.Ready = true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Museum database initialization failed. The museum routes stay off.");
        }
    }

    /// <summary>There is no default: in production it would be inside the replaceable app folder.</summary>
    private static string? ConnectionString(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configured = configuration.GetConnectionString("Museums");
        if (string.IsNullOrWhiteSpace(configured)) return null;
        var builder = new SqliteConnectionStringBuilder(configured);
        builder.DataSource = Path.GetFullPath(Path.Combine(environment.ContentRootPath, builder.DataSource));
        return builder.ToString();
    }
}

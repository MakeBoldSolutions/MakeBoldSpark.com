using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WebSpark.Portal.Areas.RecipeSpark.Models;

namespace WebSpark.Portal.Middleware;

/// <summary>
/// Middleware to validate API Key authentication for Recipe Chat API endpoints
/// </summary>
public class ApiKeyAuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiKeyAuthorizationMiddleware> _logger;
    private const string API_KEY_HEADER = "X-MoM-API-Key";
    private const string RECIPE_CHAT_PATH = "/api/v1/recipespark/chat";
    private const string RECIPE_HINTS_PATH = "/api/v1/recipespark/recipes";

    public ApiKeyAuthorizationMiddleware(
        RequestDelegate next,
        ILogger<ApiKeyAuthorizationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IConfiguration configuration)
    {
        // Only check Recipe Chat API endpoints
        var isRecipeChatPath = context.Request.Path.StartsWithSegments(RECIPE_CHAT_PATH, StringComparison.OrdinalIgnoreCase);
        var isRecipeHintsPath = context.Request.Path.StartsWithSegments(RECIPE_HINTS_PATH, StringComparison.OrdinalIgnoreCase);
        if (!isRecipeChatPath && !isRecipeHintsPath)
        {
            await _next(context);
            return;
        }

        // Extract API Key from header
        if (!context.Request.Headers.TryGetValue(API_KEY_HEADER, out var apiKeyValue) || string.IsNullOrWhiteSpace(apiKeyValue))
        {
            _logger.LogWarning("API Key missing for request to {Path} from {IpAddress}",
                context.Request.Path,
                GetClientIpAddress(context));

            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "API Key required",
                details = $"{API_KEY_HEADER} header missing"
            });
            return;
        }

        // Validate against configuration
        var apiKeys = configuration.GetSection("RecipeChat:ApiKeys").Get<List<ApiKeyConfiguration>>();

        if (apiKeys == null || !apiKeys.Any())
        {
            _logger.LogError("No API keys configured in appsettings");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "API key configuration error"
            });
            return;
        }

        var providedKey = apiKeyValue.ToString();
        ApiKeyConfiguration? validKey = null;

        foreach (var keyConfig in apiKeys)
        {
            if (!keyConfig.IsActive)
                continue;

            if (keyConfig.ExpiresDate.HasValue && keyConfig.ExpiresDate.Value < DateTime.UtcNow)
                continue;

            bool isValid = keyConfig.IsHashed
                ? ValidateHashedKey(providedKey, keyConfig.HashedKey ?? keyConfig.ApiKey)
                : providedKey == keyConfig.ApiKey;

            if (isValid)
            {
                validKey = keyConfig;
                break;
            }
        }

        if (validKey == null)
        {
            _logger.LogWarning("Invalid or expired API Key for request to {Path} from {IpAddress}",
                context.Request.Path,
                GetClientIpAddress(context));

            context.Response.StatusCode = 401;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "Invalid or expired API Key"
            });
            return;
        }

        // Log successful authentication
        _logger.LogInformation("API Key {KeyId} validated for {Path} from {IpAddress}",
            validKey.KeyId,
            context.Request.Path,
            GetClientIpAddress(context));

        // Store key ID in HttpContext for use in controllers
        context.Items["ApiKeyId"] = validKey.KeyId;

        await _next(context);
    }

    private bool ValidateHashedKey(string providedKey, string storedHash)
    {
        var providedHash = ComputeSha256Hash(providedKey);
        return providedHash.Equals(storedHash, StringComparison.OrdinalIgnoreCase);
    }

    private string ComputeSha256Hash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private string GetClientIpAddress(HttpContext context)
    {
        // Handle X-Forwarded-For for Azure App Service
        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            return forwardedFor.Split(',')[0].Trim();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}

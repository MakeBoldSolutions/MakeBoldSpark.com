using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using WebSpark.Portal.Areas.RecipeSpark.Models;

namespace WebSpark.Portal.Authentication;

/// <summary>Authenticates an existing recipe integration key without exposing it to callers.</summary>
public sealed class RecipeChatAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IConfiguration configuration, TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "RecipeChatKey";
    public const string Policy = "RecipeChatIntegration";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.User.Identity?.IsAuthenticated == true && Context.User.IsInRole("Admin"))
            return AuthenticateResult.Success(new AuthenticationTicket(Context.User, Scheme));
        var values = Request.Headers["X-MoM-API-Key"];
        if (values.Count != 1 || string.IsNullOrWhiteSpace(values[0]) || values[0]!.Length > 512)
            return AuthenticateResult.NoResult();
        var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(values[0]!));
        foreach (var key in configuration.GetSection("RecipeChat:ApiKeys").Get<List<ApiKeyConfiguration>>() ?? [])
        {
            if (!key.IsActive || key.ExpiresDate is { } expiry && expiry <= clock.GetUtcNow().UtcDateTime) continue;
            byte[] expected;
            try { expected = key.IsHashed ? Convert.FromHexString(key.HashedKey ?? key.ApiKey) : SHA256.HashData(Encoding.UTF8.GetBytes(key.ApiKey)); }
            catch (Exception exception) when (exception is FormatException or ArgumentException) { continue; }
            if (!CryptographicOperations.FixedTimeEquals(supplied, expected)) continue;
            Context.Items["ApiKeyId"] = key.KeyId;
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, key.KeyId), new Claim("scope", "recipe-chat.invoke")], Scheme);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme));
        }
        return AuthenticateResult.Fail("Invalid API Key.");
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await Response.WriteAsJsonAsync(new ApiErrorResponse { Message = "API Key is missing, invalid or expired." });
    }
}

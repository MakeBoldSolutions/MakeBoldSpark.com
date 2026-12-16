using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace MakeBoldSpark.Api.Features.Llm;

/// <summary>A caller's key as configured in <c>Llm:ServiceKeys</c>. Only the hash of the key is stored.</summary>
public sealed class ServiceKey
{
    public string Name { get; set; } = "";
    public string Hash { get; set; } = "";
    public DateTimeOffset? ExpiresAt { get; set; }

    private const string Prefix = "llmkey_";

    /// <summary>Creates a key from 32 random bytes, so a plain SHA-256 hash cannot be guessed back.</summary>
    public static string Generate() => Prefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    public static string HashOf(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    public static bool IsKey(string? value) => value is { Length: 71 } && value.StartsWith(Prefix, StringComparison.Ordinal);

    public bool Accepts(string key, DateTimeOffset now) =>
        !string.IsNullOrWhiteSpace(Name) && Hash.Length == 64 && (ExpiresAt is null || now < ExpiresAt) &&
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(HashOf(key)), Encoding.ASCII.GetBytes(Hash.ToLowerInvariant()));
}

/// <summary>
/// Accepts a long-lived service key as the bearer value. Only the LLM policy names this scheme,
/// so a key cannot authenticate anywhere else.
/// </summary>
public sealed class ServiceKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IConfiguration configuration, TimeProvider clock) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "LlmServiceKey";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) ||
            !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) || !ServiceKey.IsKey(header.Parameter))
            return Task.FromResult(AuthenticateResult.NoResult());
        var match = (configuration.GetSection("Llm:ServiceKeys").Get<List<ServiceKey>>() ?? [])
            .FirstOrDefault(key => key.Accepts(header.Parameter!, clock.GetUtcNow()));
        if (match is null) return Task.FromResult(AuthenticateResult.Fail("The service key is unknown or expired."));
        var identity = new ClaimsIdentity([new(ClaimTypes.NameIdentifier, match.Name), new("scope", LlmEndpoints.Scope)], Scheme);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme)));
    }
}

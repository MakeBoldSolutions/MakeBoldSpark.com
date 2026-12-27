using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>
/// Accepts the SupportSpark session cookie. Only the <see cref="SupportSparkSetup.MemberPolicy"/> policy names this scheme,
/// so a member session works nowhere else.
/// </summary>
public sealed class SupportSparkSessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, SupportSparkDbContext db, TimeProvider clock) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public new const string Scheme = "SupportSparkSession";
    public const string CookieName = "__Secure-SupportSpark";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out var token) || string.IsNullOrEmpty(token)) return AuthenticateResult.NoResult();
        var (hash, now) = (Hash(token), clock.GetUtcNow().UtcDateTime);
        var memberId = await db.Sessions.Where(s => s.TokenHash == hash && s.ExpiresUtc > now && s.Member.Status == MemberStatus.Active)
            .Select(s => (Guid?)s.MemberId).SingleOrDefaultAsync(Context.RequestAborted);
        if (memberId is null) return AuthenticateResult.NoResult();
        var identity = new ClaimsIdentity([new(ClaimTypes.NameIdentifier, memberId.Value.ToString())], Scheme);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme));
    }

    /// <summary>The values hashed here are random, so a fast hash cannot be guessed back.</summary>
    public static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static CookieOptions Cookie(TimeSpan? maxAge) => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = SupportSparkSetup.MemberRoute, MaxAge = maxAge, IsEssential = true,
    };
}

/// <summary>Holds back password and code guessing for one address, whether or not it has an account.</summary>
public sealed class SupportSparkSignInLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> limiter = PartitionedRateLimiter.Create<string, string>(email =>
        RateLimitPartition.GetFixedWindowLimiter(email, _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(15), PermitLimit = 10, QueueLimit = 0,
        }));

    public void Check(string normalizedEmail)
    {
        using var lease = limiter.AttemptAcquire(normalizedEmail);
        if (!lease.IsAcquired)
            throw new SupportSparkRefusal(StatusCodes.Status429TooManyRequests, "Too many attempts. Please wait 15 minutes and try again.");
    }

    public void Dispose() => limiter.Dispose();
}

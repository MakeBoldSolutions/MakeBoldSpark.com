using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace MakeBoldSpark.Api.Features.Llm;

/// <summary>Operator-only token issuance for the self-signed JWT configuration.</summary>
public static class IntegrationToken
{
    public static string Create(IConfiguration configuration, string subject, int minutes, DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(configuration["Jwt:Authority"]))
            throw new InvalidOperationException("Request an llm.invoke service token from the configured authority.");
        var key = configuration["Jwt:SigningKey"];
        if (key is null || Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("A signing key of at least 32 bytes is required.");
        if (string.IsNullOrWhiteSpace(subject) || subject.Length > 100 || minutes is < 1 or > 1440)
            throw new ArgumentException("Supply a service name up to 100 characters and a lifetime of 1–1,440 minutes.");
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            audience: configuration["Jwt:Audience"],
            claims: [new Claim(JwtRegisteredClaimNames.Sub, subject), new Claim("scope", LlmEndpoints.Scope), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))],
            notBefore: now.UtcDateTime, expires: now.AddMinutes(minutes).UtcDateTime,
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)));
    }
}

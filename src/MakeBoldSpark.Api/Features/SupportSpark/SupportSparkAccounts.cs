using System.Net.Mail;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>Account requests, sign-in, passwords and deletion.</summary>
public class SupportSparkAccounts(SupportSparkDbContext db, SupportSparkSignInLimiter limiter, TimeProvider clock)
{
    private const int MaxPending = 200;
    private static readonly PasswordHasher<SupportSparkMember> Hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));
    // Checked when an address has no account, so the answer takes as long as a wrong password.
    private static readonly string UnknownHash = Hasher.HashPassword(new(), Guid.NewGuid().ToString());

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task RequestAsync(AccountRequest input, CancellationToken ct)
    {
        var email = Email(input.Email);
        var password = NewPassword(input.Password);
        var firstName = SupportSparkText.Required(input.FirstName, 80, "Enter your first name.");
        var lastName = SupportSparkText.Optional(input.LastName, 80, "The last name is too long.");
        if (!input.AcceptPrivacy) throw SupportSparkRefusal.Invalid("Please read and accept the privacy notice.");

        var member = new SupportSparkMember
        {
            Email = email, NormalizedEmail = Normalize(email), FirstName = firstName, LastName = lastName,
            Status = MemberStatus.Pending, CreatedUtc = Now,
        };
        member.PasswordHash = Hasher.HashPassword(member, password);

        if (await db.Members.AnyAsync(m => m.NormalizedEmail == member.NormalizedEmail, ct)) return;
        if (await db.Members.CountAsync(m => m.Status == MemberStatus.Pending, ct) >= MaxPending)
            throw new SupportSparkRefusal(StatusCodes.Status503ServiceUnavailable, "We cannot take new account requests right now. Please try again later.");
        db.Members.Add(member);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(MemberResponse Member, string Token)> SignInAsync(SignInRequest input, CancellationToken ct)
    {
        var normalized = Normalize(input.Email);
        limiter.Check(normalized);
        var member = await db.Members.SingleOrDefaultAsync(m => m.NormalizedEmail == normalized, ct);
        var valid = Matches(member, input.Password);
        if (member is null || !valid) throw new SupportSparkRefusal(StatusCodes.Status401Unauthorized, "Email or password is incorrect.");
        if (member.Status == MemberStatus.Pending)
            throw new SupportSparkRefusal(StatusCodes.Status403Forbidden, "Your account is waiting for approval. Please try again later.");
        if (member.Status == MemberStatus.Blocked)
            throw new SupportSparkRefusal(StatusCodes.Status403Forbidden, "This account cannot sign in.");

        var now = Now;
        await db.Sessions.Where(s => s.ExpiresUtc <= now).ExecuteDeleteAsync(ct);
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        db.Sessions.Add(new SupportSparkSession
        {
            TokenHash = SupportSparkSessionHandler.Hash(token), MemberId = member.Id, ExpiresUtc = now + SupportSparkSessionHandler.Lifetime,
        });
        await db.SaveChangesAsync(ct);
        return (ToResponse(member), token);
    }

    public async Task SignOutAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token)) return;
        var hash = SupportSparkSessionHandler.Hash(token);
        await db.Sessions.Where(s => s.TokenHash == hash).ExecuteDeleteAsync(ct);
    }

    public async Task<MemberResponse> CurrentAsync(Guid me, CancellationToken ct) => ToResponse(await FindAsync(me, ct));

    public async Task ResetAsync(PasswordResetRequest input, CancellationToken ct)
    {
        var normalized = Normalize(input.Email);
        limiter.Check(normalized);
        var password = NewPassword(input.NewPassword);
        var (hash, now) = (SupportSparkSessionHandler.Hash(NormalizeCode(input.Code)), Now);
        var member = await db.Members.SingleOrDefaultAsync(m => m.NormalizedEmail == normalized && m.Status == MemberStatus.Active
            && m.ResetCodeHash == hash && m.ResetExpiresUtc > now, ct)
            ?? throw SupportSparkRefusal.Invalid("The email or code is wrong, or the code has expired.");
        await SetPasswordAsync(member, password, keepToken: null, ct);
    }

    public async Task ChangePasswordAsync(Guid me, PasswordChangeRequest input, string? currentToken, CancellationToken ct)
    {
        var member = await FindAsync(me, ct);
        limiter.Check(member.NormalizedEmail);
        if (!Matches(member, input.CurrentPassword)) throw SupportSparkRefusal.Invalid("Your current password is incorrect.");
        await SetPasswordAsync(member, NewPassword(input.NewPassword), currentToken, ct);
    }

    public async Task DeleteAsync(Guid me, AccountDeletionRequest input, CancellationToken ct)
    {
        var member = await FindAsync(me, ct);
        limiter.Check(member.NormalizedEmail);
        if (!Matches(member, input.Password)) throw SupportSparkRefusal.Invalid("Your password is incorrect.");
        // The database deletes updates, replies, pictures, relationships and sessions with the account.
        await db.Members.Where(m => m.Id == me).ExecuteDeleteAsync(ct);
    }

    private async Task SetPasswordAsync(SupportSparkMember member, string password, string? keepToken, CancellationToken ct)
    {
        member.PasswordHash = Hasher.HashPassword(member, password);
        member.ResetCodeHash = null;
        member.ResetExpiresUtc = null;
        await db.SaveChangesAsync(ct);
        var keep = keepToken is null ? "" : SupportSparkSessionHandler.Hash(keepToken);
        await db.Sessions.Where(s => s.MemberId == member.Id && s.TokenHash != keep).ExecuteDeleteAsync(ct);
    }

    private async Task<SupportSparkMember> FindAsync(Guid id, CancellationToken ct) =>
        await db.Members.SingleOrDefaultAsync(m => m.Id == id, ct) ?? throw SupportSparkRefusal.NotFound();

    private static bool Matches(SupportSparkMember? member, string? password) =>
        Hasher.VerifyHashedPassword(member ?? new(), member?.PasswordHash ?? UnknownHash,
            password is { Length: <= 256 } ? password : "") != PasswordVerificationResult.Failed;

    private static string NewPassword(string? password) => password is { Length: >= 12 and <= 72 } && !string.IsNullOrWhiteSpace(password)
        ? password : throw SupportSparkRefusal.Invalid("Use a password of 12 to 72 characters.");

    public static string Email(string? value)
    {
        var email = value?.Trim() ?? "";
        return email.Length is > 0 and <= 254 && !email.Any(char.IsWhiteSpace) && MailAddress.TryCreate(email, out var parsed) && parsed.Address == email
            ? email : throw SupportSparkRefusal.Invalid("Enter a valid email address.");
    }

    public static string Normalize(string? email)
    {
        var value = email?.Trim().ToUpperInvariant() ?? "";
        return value.Length <= 254 ? value : value[..254];
    }

    public static string NormalizeCode(string? code) => (code ?? "").Replace("-", "").Replace(" ", "").ToUpperInvariant();

    private static MemberResponse ToResponse(SupportSparkMember m) => new(m.Id, m.Email, m.FirstName, m.LastName, m.CreatedUtc);
}

internal static class SupportSparkText
{
    public static string Required(string? value, int max, string message)
    {
        var text = value?.Trim() ?? "";
        return text.Length > 0 && text.Length <= max ? text : throw SupportSparkRefusal.Invalid(message);
    }

    public static string? Optional(string? value, int max, string message) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, max, message);
}

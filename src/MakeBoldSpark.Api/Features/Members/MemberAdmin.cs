using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.Members;

/// <summary>Decides who has an account in one app. It never reads what members saved or wrote.</summary>
public class MemberAdmin<TContext>(TContext db, TimeProvider clock) where TContext : MemberDbContext
{
    public async Task<List<AccountResponse>> AccountsAsync(CancellationToken ct) =>
        [.. (await db.Members.AsNoTracking().ToListAsync(ct)).OrderBy(m => m.Status).ThenBy(m => m.CreatedUtc)
            .Select(m => new AccountResponse(m.Id, m.Email, m.DisplayName, m.Status.ToString().ToLowerInvariant(), m.CreatedUtc))];

    public async Task SetStatusAsync(Guid id, MemberStatus status, CancellationToken ct)
    {
        var member = await FindAsync(id, ct);
        member.Status = status;
        member.ResetCodeHash = null;
        member.ResetExpiresUtc = null;
        await db.SaveChangesAsync(ct);
        if (status != MemberStatus.Active) await db.Sessions.Where(s => s.MemberId == id).ExecuteDeleteAsync(ct);
    }

    public async Task<ResetCodeResponse> CreateResetCodeAsync(Guid id, CancellationToken ct)
    {
        var member = await FindAsync(id, ct);
        if (member.Status != MemberStatus.Active) throw MemberRefusal.NotFound();
        // No 0, 1, I or O, so it can be read out over the phone.
        var code = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 16);
        member.ResetCodeHash = MemberSessions.Hash(code);
        member.ResetExpiresUtc = clock.GetUtcNow().UtcDateTime.AddHours(24);
        await db.SaveChangesAsync(ct);
        return new(string.Join('-', code.Chunk(4).Select(part => new string(part))), member.ResetExpiresUtc.Value);
    }

    public async Task DeleteAccountAsync(Guid id, CancellationToken ct)
    {
        if (await db.Members.Where(m => m.Id == id).ExecuteDeleteAsync(ct) == 0) throw MemberRefusal.NotFound();
    }

    private async Task<Member> FindAsync(Guid id, CancellationToken ct) =>
        await db.Members.SingleOrDefaultAsync(m => m.Id == id, ct) ?? throw MemberRefusal.NotFound();
}

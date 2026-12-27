using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>What an administrator can do: decide who has an account and answer reports. There is no way to browse updates.</summary>
public class SupportSparkAdmin(SupportSparkDbContext db, TimeProvider clock)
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
        if (member.Status != MemberStatus.Active) throw SupportSparkRefusal.NotFound();
        // No 0, 1, I or O, so it can be read out over the phone.
        var code = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 16);
        member.ResetCodeHash = SupportSparkSessionHandler.Hash(code);
        member.ResetExpiresUtc = clock.GetUtcNow().UtcDateTime.AddHours(24);
        await db.SaveChangesAsync(ct);
        return new(string.Join('-', code.Chunk(4).Select(part => new string(part))), member.ResetExpiresUtc.Value);
    }

    public async Task DeleteAccountAsync(Guid id, CancellationToken ct)
    {
        if (await db.Members.Where(m => m.Id == id).ExecuteDeleteAsync(ct) == 0) throw SupportSparkRefusal.NotFound();
    }

    public Task<List<ReportResponse>> ReportsAsync(CancellationToken ct) => db.Reports.AsNoTracking().OrderBy(r => r.CreatedUtc)
        .Select(r => new ReportResponse(r.Id, r.ReporterName, r.AuthorId, r.AuthorName, r.Text, r.Pictures, r.Reason, r.CreatedUtc)).ToListAsync(ct);

    public async Task ResolveAsync(int id, bool removeMessage, CancellationToken ct)
    {
        var report = await db.Reports.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw SupportSparkRefusal.NotFound();
        if (removeMessage)
        {
            // Removing the opening message removes the update.
            await db.Conversations.Where(c => c.Messages.Any(m => m.Id == report.MessageId && m.IsOpening)).ExecuteDeleteAsync(ct);
            await db.Messages.Where(m => m.Id == report.MessageId).ExecuteDeleteAsync(ct);
        }
        db.Reports.Remove(report);
        await db.SaveChangesAsync(ct);
    }

    private async Task<SupportSparkMember> FindAsync(Guid id, CancellationToken ct) =>
        await db.Members.SingleOrDefaultAsync(m => m.Id == id, ct) ?? throw SupportSparkRefusal.NotFound();
}

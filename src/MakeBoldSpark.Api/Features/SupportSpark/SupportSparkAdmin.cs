using MakeBoldSpark.Api.Features.Members;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>Answers reports. There is no way to browse updates.</summary>
public class SupportSparkAdmin(SupportSparkDbContext db)
{
    public Task<List<ReportResponse>> ReportsAsync(CancellationToken ct) => db.Reports.AsNoTracking().OrderBy(r => r.CreatedUtc)
        .Select(r => new ReportResponse(r.Id, r.ReporterName, r.AuthorId, r.AuthorName, r.Text, r.Pictures, r.Reason, r.CreatedUtc)).ToListAsync(ct);

    public async Task ResolveAsync(int id, bool removeMessage, CancellationToken ct)
    {
        var report = await db.Reports.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw MemberRefusal.NotFound();
        if (removeMessage)
        {
            // Removing the opening message removes the update.
            await db.Conversations.Where(c => c.Messages.Any(m => m.Id == report.MessageId && m.IsOpening)).ExecuteDeleteAsync(ct);
            await db.Messages.Where(m => m.Id == report.MessageId).ExecuteDeleteAsync(ct);
        }
        db.Reports.Remove(report);
        await db.SaveChangesAsync(ct);
    }
}

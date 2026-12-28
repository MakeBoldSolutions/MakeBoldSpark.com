using System.Text.Json.Serialization;
using MakeBoldSpark.Api.Features.Members;
using MakeBoldSpark.Api.Features.Museums;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

public record FavoriteMuseum(
    [property: JsonPropertyName("museum_id")] string MuseumId,
    [property: JsonPropertyName("museum_name")] string MuseumName,
    [property: JsonPropertyName("listed")] bool Listed,
    [property: JsonPropertyName("saved_at")] DateTime SavedAt);

/// <summary>One member's favorites. The imported museums are only read, to check a museum and show its current name.</summary>
public class MuseumSparkFavorites(MuseumSparkDbContext db, MuseumDbContext museums, MuseumState museumState, TimeProvider clock)
{
    public async Task<List<FavoriteMuseum>> ListAsync(Guid me, CancellationToken ct)
    {
        var saved = await db.Favorites.AsNoTracking().Where(f => f.MemberId == me).OrderByDescending(f => f.SavedUtc).ThenBy(f => f.MuseumId).ToListAsync(ct);
        // Without museums to compare with, nothing can be said to be gone.
        if (saved.Count == 0 || !await CanCheckAsync(ct))
            return saved.ConvertAll(f => new FavoriteMuseum(f.MuseumId, f.MuseumName, true, f.SavedUtc));

        var ids = saved.ConvertAll(f => f.MuseumId);
        var names = await museums.Museums.Where(m => ids.Contains(m.MuseumId)).ToDictionaryAsync(m => m.MuseumId, m => m.MuseumName, ct);
        return saved.ConvertAll(f => new FavoriteMuseum(f.MuseumId, names.GetValueOrDefault(f.MuseumId, f.MuseumName), names.ContainsKey(f.MuseumId), f.SavedUtc));
    }

    public async Task SaveAsync(Guid me, string museumId, CancellationToken ct)
    {
        if (await IsSavedAsync()) return;
        if (!await CanCheckAsync(ct))
            throw new MemberRefusal(StatusCodes.Status503ServiceUnavailable, "Museums cannot be saved right now. Please try again later.");
        var name = await museums.Museums.Where(m => m.MuseumId == museumId).Select(m => m.MuseumName).SingleOrDefaultAsync(ct)
            ?? throw new MemberRefusal(StatusCodes.Status404NotFound, "This museum cannot be saved yet.");

        db.Favorites.Add(new Favorite { MemberId = me, MuseumId = museumId, MuseumName = name, SavedUtc = clock.GetUtcNow().UtcDateTime });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            // Two tabs can save the same museum at the same moment.
            if (!await IsSavedAsync()) throw;
        }

        Task<bool> IsSavedAsync() => db.Favorites.AsNoTracking().AnyAsync(f => f.MemberId == me && f.MuseumId == museumId, ct);
    }

    public Task RemoveAsync(Guid me, string museumId, CancellationToken ct) =>
        db.Favorites.Where(f => f.MemberId == me && f.MuseumId == museumId).ExecuteDeleteAsync(ct);

    private async Task<bool> CanCheckAsync(CancellationToken ct) => museumState.Ready && await museums.Museums.AnyAsync(ct);
}

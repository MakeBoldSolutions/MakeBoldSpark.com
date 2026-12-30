using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

public record FavoriteArtwork(
    [property: JsonPropertyName("artwork_id")] int ArtworkId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("artist")] string? Artist,
    [property: JsonPropertyName("saved_at")] DateTime SavedAt);

/// <summary>The Art Institute artworks one member saved.</summary>
public class ArtworkFavorites(MuseumSparkDbContext db, ArtInstitute museum, TimeProvider clock)
{
    public Task<List<FavoriteArtwork>> ListAsync(Guid me, CancellationToken ct) =>
        db.ArtworkFavorites.AsNoTracking().Where(f => f.MemberId == me).OrderByDescending(f => f.SavedUtc).ThenBy(f => f.ArtworkId)
            .Select(f => new FavoriteArtwork(f.ArtworkId, f.Title, f.Artist, f.SavedUtc)).ToListAsync(ct);

    public async Task SaveAsync(Guid me, int artworkId, CancellationToken ct)
    {
        if (await IsSavedAsync()) return;
        var artwork = await museum.FindAsync(artworkId, ct);
        db.ArtworkFavorites.Add(new ArtworkFavorite
        {
            MemberId = me, ArtworkId = artworkId, Title = artwork.Title ?? "Untitled", Artist = artwork.Artist, SavedUtc = clock.GetUtcNow().UtcDateTime,
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            // Two tabs can save the same artwork at the same moment.
            if (!await IsSavedAsync()) throw;
        }

        Task<bool> IsSavedAsync() => db.ArtworkFavorites.AsNoTracking().AnyAsync(f => f.MemberId == me && f.ArtworkId == artworkId, ct);
    }

    public Task RemoveAsync(Guid me, int artworkId, CancellationToken ct) =>
        db.ArtworkFavorites.Where(f => f.MemberId == me && f.ArtworkId == artworkId).ExecuteDeleteAsync(ct);
}

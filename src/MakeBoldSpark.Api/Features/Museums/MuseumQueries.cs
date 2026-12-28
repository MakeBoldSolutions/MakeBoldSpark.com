using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace MakeBoldSpark.Api.Features.Museums;

public record MuseumFilter
{
    public string? Text { get; init; }
    public string? Country { get; init; }
    public string? StateProvince { get; init; }
    public string? City { get; init; }
    public string? MuseumType { get; init; }
    public string? PrimaryDomain { get; init; }
    public int? Reputation { get; init; }
    public int? CollectionTier { get; init; }
    public bool? IsScored { get; init; }
    public string Sort { get; init; } = MuseumQueries.Sorts[0];
    public bool Descending { get; init; }
    public int Limit { get; init; } = 50;
    public int Offset { get; init; }
}

public sealed class MuseumQueries(MuseumDbContext db)
{
    public static readonly string[] Sorts = ["museum_name", "state_province", "city", "priority_score", "overall_quality_score"];

    public async Task<MuseumPage> ListAsync(MuseumFilter filter, CancellationToken ct)
    {
        var query = db.Museums.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Text))
        {
            var text = MuseumImporter.Searchable(filter.Text.Trim());
            query = query.Where(m => m.SearchText.Contains(text));
        }
        if (filter.Country is { } country) query = query.Where(m => m.Country == country);
        if (filter.StateProvince is { } state) query = query.Where(m => m.StateProvince == state);
        if (filter.City is { } city) query = query.Where(m => m.City == city);
        if (filter.MuseumType is { } type) query = query.Where(m => m.MuseumType == type);
        if (filter.PrimaryDomain is { } domain) query = query.Where(m => m.PrimaryDomain == domain);
        if (filter.Reputation is { } reputation) query = query.Where(m => m.Reputation == reputation);
        if (filter.CollectionTier is { } tier) query = query.Where(m => m.CollectionTier == tier);
        if (filter.IsScored is { } scored) query = query.Where(m => m.IsScored == scored);

        await using var snapshot = await SnapshotAsync(ct);
        var total = await query.CountAsync(ct);
        var results = await Sorted(query, filter).Skip(filter.Offset).Take(filter.Limit)
            .Select(m => new MuseumSummary(m.MuseumId, m.MuseumName, m.Country, m.StateProvince, m.City, m.MuseumType, m.PrimaryDomain, m.Status,
                m.Website, m.TimeNeeded, m.IsScored, m.Reputation, m.CollectionTier, m.PriorityScore, m.OverallQualityScore))
            .ToListAsync(ct);
        return new(total, filter.Limit, filter.Offset, results);
    }

    public Task<Museum?> FindAsync(string museumId, CancellationToken ct) =>
        db.Museums.AsNoTracking().FirstOrDefaultAsync(m => m.MuseumId == museumId, ct);

    public async Task<MuseumFacets> FacetsAsync(CancellationToken ct)
    {
        await using var snapshot = await SnapshotAsync(ct);
        return new(
            await Count(db.Museums.Select(m => (string?)m.Country)),
            await Count(db.Museums.Select(m => (string?)m.StateProvince)),
            await Count(db.Museums.Select(m => (string?)m.MuseumType)),
            await Count(db.Museums.Select(m => m.PrimaryDomain)));

        async Task<List<MuseumFacet>> Count(IQueryable<string?> values) =>
            [.. (await values.Where(v => v != null).GroupBy(v => v).Select(g => new { Value = g.Key!, Count = g.Count() }).OrderBy(g => g.Value).ToListAsync(ct))
                .Select(g => new MuseumFacet(g.Value, g.Count))];
    }

    /// <summary>Museums without a value come last in either direction.</summary>
    private static IQueryable<Museum> Sorted(IQueryable<Museum> query, MuseumFilter filter)
    {
        var down = filter.Descending;
        var sorted = filter.Sort switch
        {
            "museum_name" => down ? query.OrderByDescending(m => m.MuseumName) : query.OrderBy(m => m.MuseumName),
            "state_province" => down ? query.OrderByDescending(m => m.StateProvince) : query.OrderBy(m => m.StateProvince),
            "city" => down ? query.OrderByDescending(m => m.City) : query.OrderBy(m => m.City),
            "priority_score" => down ? query.OrderBy(m => m.PriorityScore == null).ThenByDescending(m => m.PriorityScore)
                : query.OrderBy(m => m.PriorityScore == null).ThenBy(m => m.PriorityScore),
            "overall_quality_score" => down ? query.OrderBy(m => m.OverallQualityScore == null).ThenByDescending(m => m.OverallQualityScore)
                : query.OrderBy(m => m.OverallQualityScore == null).ThenBy(m => m.OverallQualityScore),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter.Sort, "Unknown sort"),
        };
        return sorted.ThenBy(m => m.MuseumName).ThenBy(m => m.MuseumId);
    }

    /// <summary>Several queries that see the same museums, even if an import finishes between them. It does not block the import.</summary>
    private async Task<IDbContextTransaction> SnapshotAsync(CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct);
        var transaction = ((SqliteConnection)db.Database.GetDbConnection()).BeginTransaction(deferred: true);
        return (await db.Database.UseTransactionAsync(transaction, ct))!;
    }
}

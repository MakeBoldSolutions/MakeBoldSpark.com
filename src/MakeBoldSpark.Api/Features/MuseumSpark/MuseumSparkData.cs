using MakeBoldSpark.Api.Features.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

/// <summary>A museum one member saved. It has no link to the imported museums, so an import cannot change or remove it.</summary>
public class Favorite
{
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public string MuseumId { get; set; } = "";
    /// <summary>The name when it was saved, shown once the museum is no longer listed.</summary>
    public string MuseumName { get; set; } = "";
    public DateTime SavedUtc { get; set; }
}

/// <summary>An artwork of the Art Institute of Chicago that one member saved, with its title and artist at that time.</summary>
public class ArtworkFavorite
{
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int ArtworkId { get; set; }
    public string Title { get; set; } = "";
    public string? Artist { get; set; }
    public DateTime SavedUtc { get; set; }
}

/// <summary>
/// MuseumSpark's members and what they saved (ADR 0022). Unlike the museums, this cannot be imported again: back it up.
/// Add a migration with: dotnet ef migrations add Name --context MuseumSparkDbContext --output-dir Features/MuseumSpark/Migrations
/// </summary>
public class MuseumSparkDbContext(DbContextOptions<MuseumSparkDbContext> options) : MemberDbContext(options)
{
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<ArtworkFavorite> ArtworkFavorites => Set<ArtworkFavorite>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<Favorite>(favorite =>
        {
            favorite.HasKey(f => new { f.MemberId, f.MuseumId });
            favorite.HasOne(f => f.Member).WithMany().HasForeignKey(f => f.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<ArtworkFavorite>(favorite =>
        {
            favorite.HasKey(f => new { f.MemberId, f.ArtworkId });
            favorite.HasOne(f => f.Member).WithMany().HasForeignKey(f => f.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

public class MuseumSparkDbContextFactory : IDesignTimeDbContextFactory<MuseumSparkDbContext>
{
    public MuseumSparkDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MuseumSparkDbContext>().UseSqlite("Data Source=design-time-only.db").Options);
}

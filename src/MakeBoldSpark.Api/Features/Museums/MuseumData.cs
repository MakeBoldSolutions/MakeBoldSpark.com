using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MakeBoldSpark.Api.Features.Museums;

/// <summary>A record of each import, kept whether or not it succeeded.</summary>
public class MuseumImport
{
    public int Id { get; set; }
    public DateTime StartedUtc { get; set; }
    public string StartedBy { get; set; } = "";
    public string? SourceGeneratedAt { get; set; }
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }
    public int Removed { get; set; }
    /// <summary>Null when the import succeeded.</summary>
    public string? Failure { get; set; }
}

/// <summary>
/// Museums are kept in their own SQLite database. They can be imported again at any time.
/// Add a migration with: dotnet ef migrations add Name --context MuseumDbContext --output-dir Features/Museums/Migrations
/// </summary>
public class MuseumDbContext(DbContextOptions<MuseumDbContext> options) : DbContext(options)
{
    public DbSet<Museum> Museums => Set<Museum>();
    public DbSet<MuseumImport> Imports => Set<MuseumImport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Museum>(museum =>
        {
            museum.HasKey(m => m.MuseumId);
            // Filters and sorting ignore capitals.
            foreach (var column in new[] { nameof(Museum.MuseumName), nameof(Museum.Country), nameof(Museum.StateProvince), nameof(Museum.City), nameof(Museum.MuseumType), nameof(Museum.PrimaryDomain) })
                museum.Property<string>(column).UseCollation("NOCASE");
            museum.HasIndex(m => m.MuseumName);
            museum.HasIndex(m => m.StateProvince);
        });
    }
}

public class MuseumDbContextFactory : IDesignTimeDbContextFactory<MuseumDbContext>
{
    public MuseumDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MuseumDbContext>().UseSqlite("Data Source=museums-design.db").Options);
}

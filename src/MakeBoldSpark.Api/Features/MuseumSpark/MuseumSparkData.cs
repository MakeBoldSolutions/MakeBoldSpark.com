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

/// <summary>A trip of one member. The site makes the ID, so it is only unique together with the member.</summary>
public class SavedTrip
{
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public string TripId { get; set; } = "";
    public int Version { get; set; }
    public string Name { get; set; } = "";
    public DateOnly? StartDate { get; set; }
    public string StartTown { get; set; } = "";
    public string Note { get; set; } = "";
    /// <summary>The to-do notes that are done in this trip.</summary>
    public List<string> Done { get; set; } = [];
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public class TripDay
{
    public Guid MemberId { get; set; }
    public string TripId { get; set; } = "";
    /// <summary>From 1.</summary>
    public int Day { get; set; }
    /// <summary>The town for the night after it, or "" for the same as the night before.</summary>
    public string NightTown { get; set; } = "";
}

/// <summary>A stop has no link to the imported museums, so an import cannot change or remove it.</summary>
public class TripStop
{
    public Guid MemberId { get; set; }
    public string TripId { get; set; } = "";
    public int Position { get; set; }
    public string Type { get; set; } = "";
    public string MuseumId { get; set; } = "";
    public string MuseumName { get; set; } = "";
    /// <summary>From 1, or 0 for a stop without a day.</summary>
    public int Day { get; set; }
    public int? Minutes { get; set; }
}

public class MuseumNote
{
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public string NoteId { get; set; } = "";
    public int Version { get; set; }
    public string MuseumId { get; set; } = "";
    public string MuseumName { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
}

/// <summary>The programs that a member's membership card is in.</summary>
public class MemberCards
{
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public List<string> Cards { get; set; } = [];
}

/// <summary>A museum that a member has been to. There is one for each museum. It has no link to the imported museums, so an import cannot change or remove it.</summary>
public class Visit
{
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public string MuseumId { get; set; } = "";
    public string MuseumName { get; set; } = "";
    public DateOnly? VisitedOn { get; set; }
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
    public DbSet<SavedTrip> Trips => Set<SavedTrip>();
    public DbSet<TripDay> TripDays => Set<TripDay>();
    public DbSet<TripStop> TripStops => Set<TripStop>();
    public DbSet<MuseumNote> Notes => Set<MuseumNote>();
    public DbSet<MemberCards> Cards => Set<MemberCards>();
    public DbSet<Visit> Visits => Set<Visit>();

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
        model.Entity<SavedTrip>(trip =>
        {
            trip.HasKey(t => new { t.MemberId, t.TripId });
            trip.HasOne(t => t.Member).WithMany().HasForeignKey(t => t.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<TripDay>(day =>
        {
            day.HasKey(d => new { d.MemberId, d.TripId, d.Day });
            day.HasOne<SavedTrip>().WithMany().HasForeignKey(d => new { d.MemberId, d.TripId }).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<TripStop>(stop =>
        {
            stop.HasKey(s => new { s.MemberId, s.TripId, s.Position });
            stop.HasOne<SavedTrip>().WithMany().HasForeignKey(s => new { s.MemberId, s.TripId }).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<MuseumNote>(note =>
        {
            note.HasKey(n => new { n.MemberId, n.NoteId });
            note.HasOne(n => n.Member).WithMany().HasForeignKey(n => n.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<MemberCards>(cards =>
        {
            cards.HasKey(c => c.MemberId);
            cards.HasOne(c => c.Member).WithMany().HasForeignKey(c => c.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<Visit>(visit =>
        {
            visit.HasKey(v => new { v.MemberId, v.MuseumId });
            visit.HasOne(v => v.Member).WithMany().HasForeignKey(v => v.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}

public class MuseumSparkDbContextFactory : IDesignTimeDbContextFactory<MuseumSparkDbContext>
{
    public MuseumSparkDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MuseumSparkDbContext>().UseSqlite("Data Source=design-time-only.db").Options);
}

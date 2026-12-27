using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MakeBoldSpark.Api.Features.SupportSpark;

public enum MemberStatus { Pending, Active, Blocked }
public enum SupporterStatus { Pending, Accepted, Rejected }

public class SupportSparkMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? LastName { get; set; }
    public MemberStatus Status { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string? ResetCodeHash { get; set; }
    public DateTime? ResetExpiresUtc { get; set; }

    public string DisplayName => $"{FirstName} {LastName}".Trim();
}

/// <summary>A signed-in browser. Only the hash of the cookie value is stored.</summary>
public class SupportSparkSession
{
    public string TokenHash { get; set; } = "";
    public Guid MemberId { get; set; }
    public SupportSparkMember Member { get; set; } = null!;
    public DateTime ExpiresUtc { get; set; }
}

public class SupportSparkConversation
{
    public int Id { get; set; }
    public Guid MemberId { get; set; }
    public SupportSparkMember Member { get; set; } = null!;
    public string Title { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public List<SupportSparkMessage> Messages { get; set; } = [];
}

public class SupportSparkMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int ConversationId { get; set; }
    public SupportSparkConversation Conversation { get; set; } = null!;
    public Guid AuthorId { get; set; }
    public SupportSparkMember Author { get; set; } = null!;
    public string Content { get; set; } = "";
    /// <summary>The opening message is the update itself and is deleted only with it.</summary>
    public bool IsOpening { get; set; }
    public DateTime CreatedUtc { get; set; }
    public List<SupportSparkImage> Images { get; set; } = [];
}

/// <summary>Private to its owner until it is attached to a message.</summary>
public class SupportSparkImage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public SupportSparkMember Owner { get; set; } = null!;
    public Guid? MessageId { get; set; }
    public SupportSparkMessage? Message { get; set; }
    public int Position { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public DateTime CreatedUtc { get; set; }
}

/// <summary>An invitation by address. <see cref="SupporterId"/> is set when the invited person accepts.</summary>
public class SupportSparkSupporter
{
    public int Id { get; set; }
    public Guid MemberId { get; set; }
    public SupportSparkMember Member { get; set; } = null!;
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public Guid? SupporterId { get; set; }
    public SupportSparkMember? Supporter { get; set; }
    public SupporterStatus Status { get; set; }
    public DateTime CreatedUtc { get; set; }
}

/// <summary>Holds its own copy of the text and no foreign keys, so deleting the message does not hide it.</summary>
public class SupportSparkReport
{
    public int Id { get; set; }
    public Guid ReporterId { get; set; }
    public string ReporterName { get; set; } = "";
    public Guid MessageId { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = "";
    public string Text { get; set; } = "";
    public int Pictures { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
}

/// <summary>SupportSpark's own database. Nothing else in ApiSpark reads or writes it (ADR 0020).</summary>
public class SupportSparkDbContext(DbContextOptions<SupportSparkDbContext> options) : DbContext(options)
{
    public DbSet<SupportSparkMember> Members => Set<SupportSparkMember>();
    public DbSet<SupportSparkSession> Sessions => Set<SupportSparkSession>();
    public DbSet<SupportSparkConversation> Conversations => Set<SupportSparkConversation>();
    public DbSet<SupportSparkMessage> Messages => Set<SupportSparkMessage>();
    public DbSet<SupportSparkImage> Images => Set<SupportSparkImage>();
    public DbSet<SupportSparkSupporter> Supporters => Set<SupportSparkSupporter>();
    public DbSet<SupportSparkReport> Reports => Set<SupportSparkReport>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcConverter>();
        configuration.Properties<MemberStatus>().HaveConversion<string>().HaveMaxLength(20);
        configuration.Properties<SupporterStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<SupportSparkMember>(member =>
        {
            member.ToTable("Members");
            member.Ignore(m => m.DisplayName);
            member.HasIndex(m => m.NormalizedEmail).IsUnique();
        });
        model.Entity<SupportSparkSession>(session =>
        {
            session.ToTable("Sessions").HasKey(s => s.TokenHash);
            session.HasOne(s => s.Member).WithMany().HasForeignKey(s => s.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<SupportSparkConversation>(conversation =>
        {
            conversation.ToTable("Conversations");
            conversation.HasOne(c => c.Member).WithMany().HasForeignKey(c => c.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<SupportSparkMessage>(message =>
        {
            message.ToTable("Messages");
            message.HasOne(m => m.Conversation).WithMany(c => c.Messages).HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
            message.HasOne(m => m.Author).WithMany().HasForeignKey(m => m.AuthorId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<SupportSparkImage>(image =>
        {
            image.ToTable("Images");
            image.HasOne(i => i.Owner).WithMany().HasForeignKey(i => i.OwnerId).OnDelete(DeleteBehavior.Cascade);
            image.HasOne(i => i.Message).WithMany(m => m.Images).HasForeignKey(i => i.MessageId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<SupportSparkSupporter>(supporter =>
        {
            supporter.ToTable("Supporters");
            supporter.HasOne(s => s.Member).WithMany().HasForeignKey(s => s.MemberId).OnDelete(DeleteBehavior.Cascade);
            supporter.HasOne(s => s.Supporter).WithMany().HasForeignKey(s => s.SupporterId).OnDelete(DeleteBehavior.Cascade);
            supporter.HasIndex(s => new { s.MemberId, s.NormalizedEmail }).IsUnique();
            supporter.HasIndex(s => s.NormalizedEmail);
        });
        model.Entity<SupportSparkReport>().ToTable("Reports");
    }

    /// <summary>SQLite returns times without a kind; without this, browsers would read them as local time.</summary>
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}

/// <summary>Lets <c>dotnet ef migrations</c> build the context without starting the site.</summary>
public class SupportSparkDbContextFactory : IDesignTimeDbContextFactory<SupportSparkDbContext>
{
    public SupportSparkDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SupportSparkDbContext>().UseSqlite("Data Source=design-time-only.db").Options);
}

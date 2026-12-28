using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MakeBoldSpark.Api.Features.Members;

public enum MemberStatus { Pending, Active, Blocked }

public class Member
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
public class MemberSession
{
    public string TokenHash { get; set; } = "";
    public Guid MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public DateTime ExpiresUtc { get; set; }
}

/// <summary>One app's own database: its accounts and sessions, and whatever the app adds. No other app reads or writes it.</summary>
public abstract class MemberDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberSession> Sessions => Set<MemberSession>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcConverter>();
        configuration.Properties<MemberStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Member>(member =>
        {
            member.ToTable("Members");
            member.Ignore(m => m.DisplayName);
            member.HasIndex(m => m.NormalizedEmail).IsUnique();
        });
        model.Entity<MemberSession>(session =>
        {
            session.ToTable("Sessions").HasKey(s => s.TokenHash);
            session.HasOne(s => s.Member).WithMany().HasForeignKey(s => s.MemberId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>SQLite returns times without a kind; without this, browsers would read them as local time.</summary>
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}

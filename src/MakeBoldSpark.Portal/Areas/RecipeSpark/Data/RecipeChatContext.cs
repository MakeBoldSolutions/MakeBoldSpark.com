using Microsoft.EntityFrameworkCore;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;

namespace WebSpark.Portal.Areas.RecipeSpark.Data;

/// <summary>
/// Entity Framework DbContext for Recipe Chat database.
/// </summary>
public class RecipeChatContext : DbContext
{
    public RecipeChatContext(DbContextOptions<RecipeChatContext> options)
        : base(options)
    {
    }

    public DbSet<ChatSessionEntity> ChatSessions { get; set; } = null!;
    public DbSet<ChatMessageEntity> ChatMessages { get; set; } = null!;
    public DbSet<ChatHintEntity> ChatHints { get; set; } = null!;
    public DbSet<MessageRatingEntity> MessageRatings { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ChatSessionEntity configuration
        modelBuilder.Entity<ChatSessionEntity>(entity =>
        {
            entity.HasKey(e => e.SessionId);

            entity.HasIndex(e => e.SessionToken)
                  .IsUnique();

            entity.HasIndex(e => e.RecipeId);

            entity.HasIndex(e => e.CreatedAt);

            entity.HasIndex(e => e.ExpiresAt);

            entity.HasMany(e => e.Messages)
                  .WithOne(m => m.Session)
                  .HasForeignKey(m => m.SessionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ChatMessageEntity configuration
        modelBuilder.Entity<ChatMessageEntity>(entity =>
        {
            entity.HasKey(e => e.MessageId);

            entity.HasIndex(e => e.SessionId);

            entity.HasIndex(e => e.Timestamp);

            entity.HasMany(e => e.Ratings)
                  .WithOne(r => r.Message)
                  .HasForeignKey(r => r.MessageId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ChatHintEntity configuration
        modelBuilder.Entity<ChatHintEntity>(entity =>
        {
            entity.HasKey(e => e.HintId);

            entity.HasIndex(e => e.RecipeId);

            entity.HasIndex(e => new { e.Category, e.Priority });
        });

        // MessageRatingEntity configuration
        modelBuilder.Entity<MessageRatingEntity>(entity =>
        {
            entity.HasKey(e => e.RatingId);

            entity.HasIndex(e => e.MessageId);

            entity.HasIndex(e => e.SessionId);

            entity.HasIndex(e => e.Timestamp);

            // Unique constraint: one rating per message per IP
            entity.HasIndex(e => new { e.MessageId, e.IpAddress })
                  .IsUnique();
        });
    }
}

using Microsoft.EntityFrameworkCore;
using WebSpark.Portal.Areas.RecipeSpark.Data;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

/// <summary>
/// Background service for cleaning up expired and deleted chat sessions
/// Runs daily at 2 AM UTC
/// </summary>
public class SessionCleanupService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SessionCleanupService> _logger;
    private readonly TimeSpan _cleanupInterval = TimeSpan.FromHours(24);
    private readonly int _retentionDays = 7;

    public SessionCleanupService(
        IServiceProvider serviceProvider,
        ILogger<SessionCleanupService> logger,
        IConfiguration configuration)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;

        // Load retention days from configuration
        _retentionDays = configuration.GetValue<int>("RecipeChat:DataRetentionDays", 7);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SessionCleanupService started. Will run daily at 2 AM UTC.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Calculate next execution time (next 2 AM UTC)
                var now = DateTime.UtcNow;
                var nextRun = new DateTime(now.Year, now.Month, now.Day, 2, 0, 0, DateTimeKind.Utc);
                
                // If it's past 2 AM today, schedule for tomorrow
                if (now.Hour >= 2)
                {
                    nextRun = nextRun.AddDays(1);
                }

                var delay = nextRun - now;
                _logger.LogInformation("Next cleanup scheduled for {NextRun} UTC ({Delay} from now)", 
                    nextRun, delay);

                // Wait until 2 AM UTC
                await Task.Delay(delay, stoppingToken);

                // Run cleanup
                await CleanupOldSessionsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Service is stopping
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in SessionCleanupService execution loop");
                // Wait 1 hour before retrying on error
                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }

        _logger.LogInformation("SessionCleanupService stopped.");
    }

    private async Task CleanupOldSessionsAsync(CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Starting session cleanup at {Timestamp} UTC", DateTime.UtcNow);

            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<RecipeChatContext>();

            var cutoffDate = DateTime.UtcNow.AddDays(-_retentionDays);

            // Find sessions to delete:
            // 1. Expired sessions older than retention days
            // 2. Deleted sessions older than retention days
            var sessionsToDelete = await context.ChatSessions
                .Where(s => s.CreatedAt < cutoffDate && 
                           (s.ExpiresAt < DateTime.UtcNow || s.Status == "deleted"))
                .ToListAsync(cancellationToken);

            if (sessionsToDelete.Count == 0)
            {
                _logger.LogInformation("No sessions to clean up");
                return;
            }

            // Delete associated messages first (due to foreign key constraints)
            var sessionIds = sessionsToDelete.Select(s => s.SessionId).ToList();
            
            var messagesToDelete = await context.ChatMessages
                .Where(m => sessionIds.Contains(m.SessionId))
                .ToListAsync(cancellationToken);

            var ratingsToDelete = await context.MessageRatings
                .Where(r => sessionIds.Contains(r.SessionId))
                .ToListAsync(cancellationToken);

            // Delete in order: ratings → messages → sessions
            context.MessageRatings.RemoveRange(ratingsToDelete);
            context.ChatMessages.RemoveRange(messagesToDelete);
            context.ChatSessions.RemoveRange(sessionsToDelete);

            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Cleanup completed: Deleted {SessionCount} sessions, {MessageCount} messages, {RatingCount} ratings (older than {CutoffDate} UTC)",
                sessionsToDelete.Count,
                messagesToDelete.Count,
                ratingsToDelete.Count,
                cutoffDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during session cleanup");
            throw;
        }
    }
}

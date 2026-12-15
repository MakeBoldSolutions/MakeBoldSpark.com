using Microsoft.EntityFrameworkCore;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Data;

/// <summary>
/// Unit tests for RecipeChatContext EF Core configurations
/// Test T076: Verify indexes, cascade deletes, constraints
/// </summary>
[TestClass]
public class RecipeChatContextTests : IDisposable
{
    private RecipeChatContext? _context;

    [TestInitialize]
    public void Setup()
    {
        var options = new DbContextOptionsBuilder<RecipeChatContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

        _context = new RecipeChatContext(options);
        _context.Database.OpenConnection();
        _context.Database.EnsureCreated();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_context != null)
        {
            _context.Database.CloseConnection();
            _context.Dispose();
            _context = null;
        }
    }

    public void Dispose()
    {
        Cleanup();
    }

    /// <summary>
    /// Test: SessionToken has unique index
    /// </summary>
    [TestMethod]
    public async Task SessionToken_UniqueConstraint_PreventsDuplicates()
    {
        // Arrange
        var sessionToken = "duplicate-token-12345678901234567890";
        
        var session1 = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = sessionToken,
            RecipeId = 1,
            RecipeName = "Test Recipe 1",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        var session2 = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = sessionToken, // Duplicate
            RecipeId = 2,
            RecipeName = "Test Recipe 2",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        // Act
        _context!.ChatSessions.Add(session1);
        await _context.SaveChangesAsync();

        _context.ChatSessions.Add(session2);
        Func<Task> act = async () => await _context.SaveChangesAsync(); // Should throw DbUpdateException

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// Test: Cascade delete - Deleting session deletes its messages
    /// </summary>
    [TestMethod]
    public async Task CascadeDelete_Session_DeletesMessages()
    {
        // Arrange
        var session = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        var message1 = new ChatMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SessionId = session.SessionId,
            Role = "user",
            Content = "Test message 1",
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        };

        var message2 = new ChatMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SessionId = session.SessionId,
            Role = "assistant",
            Content = "Test response 1",
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        };

        _context!.ChatSessions.Add(session);
        _context.ChatMessages.AddRange(message1, message2);
        await _context.SaveChangesAsync();

        // Act: Delete session
        _context.ChatSessions.Remove(session);
        await _context.SaveChangesAsync();

        // Assert: Messages should be cascade deleted
        var messagesExist = await _context.ChatMessages
            .AnyAsync(m => m.MessageId == message1.MessageId || m.MessageId == message2.MessageId);

        messagesExist.Should().BeFalse();
    }

    /// <summary>
    /// Test: Cascade delete - Deleting message deletes its ratings
    /// </summary>
    [TestMethod]
    public async Task CascadeDelete_Message_DeletesRatings()
    {
        // Arrange
        var session = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        var message = new ChatMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SessionId = session.SessionId,
            Role = "assistant",
            Content = "Test response",
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        };

        var rating = new MessageRatingEntity
        {
            MessageId = message.MessageId,
            SessionId = session.SessionId,
            Rating = 1,
            FeedbackText = "Helpful!",
            Timestamp = DateTime.UtcNow,
            IpAddress = "127.0.0.1"
        };

        _context!.ChatSessions.Add(session);
        _context.ChatMessages.Add(message);
        _context.MessageRatings.Add(rating);
        await _context.SaveChangesAsync();

        // Act: Delete message
        _context.ChatMessages.Remove(message);
        await _context.SaveChangesAsync();

        // Assert: Rating should be cascade deleted
        var ratingExists = await _context.MessageRatings.AnyAsync(r => r.RatingId == rating.RatingId);
        ratingExists.Should().BeFalse();
    }

    /// <summary>
    /// Test: MessageRating unique constraint (MessageId + IpAddress)
    /// </summary>
    [TestMethod]
    public async Task MessageRating_UniqueConstraint_MessageIdAndIpAddress()
    {
        // Arrange
        var session = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        var message = new ChatMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SessionId = session.SessionId,
            Role = "assistant",
            Content = "Test response",
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        };

        var rating1 = new MessageRatingEntity
        {
            MessageId = message.MessageId,
            SessionId = session.SessionId,
            Rating = 1,
            FeedbackText = "First rating",
            Timestamp = DateTime.UtcNow,
            IpAddress = "127.0.0.1"
        };

        var rating2 = new MessageRatingEntity
        {
            MessageId = message.MessageId, // Same message
            SessionId = session.SessionId,
            Rating = -1,
            FeedbackText = "Second rating",
            Timestamp = DateTime.UtcNow,
            IpAddress = "127.0.0.1" // Same IP
        };

        _context!.ChatSessions.Add(session);
        _context.ChatMessages.Add(message);
        _context.MessageRatings.Add(rating1);
        await _context.SaveChangesAsync();

        // Act: Try to add duplicate rating
        _context.MessageRatings.Add(rating2);
        Func<Task> act = async () => await _context.SaveChangesAsync(); // Should throw DbUpdateException

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    /// <summary>
    /// Test: Multiple ratings allowed from different IPs
    /// </summary>
    [TestMethod]
    public async Task MessageRating_DifferentIPs_AllowsMultipleRatings()
    {
        // Arrange
        var session = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        var message = new ChatMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SessionId = session.SessionId,
            Role = "assistant",
            Content = "Test response",
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        };

        var rating1 = new MessageRatingEntity
        {
            MessageId = message.MessageId,
            SessionId = session.SessionId,
            Rating = 1,
            Timestamp = DateTime.UtcNow,
            IpAddress = "127.0.0.1"
        };

        var rating2 = new MessageRatingEntity
        {
            MessageId = message.MessageId,
            SessionId = session.SessionId,
            Rating = 1,
            Timestamp = DateTime.UtcNow,
            IpAddress = "192.168.1.1" // Different IP
        };

        _context!.ChatSessions.Add(session);
        _context.ChatMessages.Add(message);
        _context.MessageRatings.AddRange(rating1, rating2);

        // Act
        await _context.SaveChangesAsync();

        // Assert: Both ratings saved successfully
        var savedRatings = await _context.MessageRatings
            .Where(r => r.MessageId == message.MessageId)
            .CountAsync();

        savedRatings.Should().Be(2);
    }

    /// <summary>
    /// Test: Indexes created correctly for performance
    /// </summary>
    [TestMethod]
    public void DatabaseSchema_HasRequiredIndexes()
    {
        // Arrange & Act
        var model = _context!.Model;
        var sessionEntity = model.FindEntityType(typeof(ChatSessionEntity));
        var messageEntity = model.FindEntityType(typeof(ChatMessageEntity));
        var hintEntity = model.FindEntityType(typeof(ChatHintEntity));
        var ratingEntity = model.FindEntityType(typeof(MessageRatingEntity));

        // Assert: Session indexes
        sessionEntity.Should().NotBeNull();
        var sessionIndexes = sessionEntity!.GetIndexes().ToList();
        sessionIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "SessionToken") && i.IsUnique);
        sessionIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "RecipeId"));
        sessionIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "CreatedAt"));
        sessionIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "ExpiresAt"));

        // Assert: Message indexes
        messageEntity.Should().NotBeNull();
        var messageIndexes = messageEntity!.GetIndexes().ToList();
        messageIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "SessionId"));
        messageIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "Timestamp"));

        // Assert: Hint indexes
        hintEntity.Should().NotBeNull();
        var hintIndexes = hintEntity!.GetIndexes().ToList();
        hintIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "RecipeId"));

        // Assert: Rating indexes
        ratingEntity.Should().NotBeNull();
        var ratingIndexes = ratingEntity!.GetIndexes().ToList();
        ratingIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "MessageId"));
        ratingIndexes.Should().Contain(i => i.Properties.Any(p => p.Name == "SessionId"));
    }

    /// <summary>
    /// Test: Navigation properties configured correctly
    /// </summary>
    [TestMethod]
    public async Task NavigationProperties_SessionToMessages_WorksCorrectly()
    {
        // Arrange
        var session = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddHours(2)
        };

        session.Messages.Add(new ChatMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"),
            SessionId = session.SessionId,
            Role = "user",
            Content = "Test",
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        });

        _context!.ChatSessions.Add(session);
        await _context.SaveChangesAsync();

        // Act
        var retrieved = await _context.ChatSessions
            .Include(s => s.Messages)
            .FirstAsync(s => s.SessionId == session.SessionId);

        // Assert
        retrieved.Messages.Should().HaveCount(1);
        retrieved.Messages.First().Content.Should().Be("Test");
    }
}

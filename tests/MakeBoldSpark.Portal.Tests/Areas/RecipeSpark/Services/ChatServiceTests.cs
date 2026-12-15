using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;
using WebSpark.Portal.Areas.RecipeSpark.Services;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Services;

/// <summary>
/// Unit tests for ChatService using in-memory database
/// Tests T069-T071: CreateSessionAsync, SendMessageAsync validation and business logic
/// </summary>
[TestClass]
public partial class ChatServiceTests
{
    private RecipeChatContext? _context;
    private Mock<IRecipeService>? _mockRecipeService;
    private Mock<IRecipeChatLLMService>? _mockLLMService;
    private Mock<IHttpContextAccessor>? _mockHttpContextAccessor;
    private Mock<ILogger<ChatService>>? _mockLogger;
    private ChatService? _service;
    private SqliteConnection? _connection;

    private static RecipeChatCompletionResult Completion(string text) => new(text, new ModelProfileResolver(new ConfigurationBuilder().Build()).Resolve(ModelProfiles.RecipeChat));

    [TestInitialize]
    public async Task Setup()
    {
        // Keep one isolated, real SQLite connection open for each test.
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<RecipeChatContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new RecipeChatContext(options);
        await _context.Database.EnsureCreatedAsync();

        // Setup mocks
        _mockRecipeService = new Mock<IRecipeService>();
        _mockLLMService = new Mock<IRecipeChatLLMService>();
        _mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
        _mockLogger = new Mock<ILogger<ChatService>>();

        // Setup default recipe service behavior
        _mockRecipeService.Setup(s => s.GetAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RecipeModel
            {
                Id = 1,
                Name = "Test Recipe",
                Ingredients = "flour, sugar, eggs",
                Instructions = "Mix and bake"
            });

        // Use real ConfigurationBuilder — IConfiguration.GetValue<T>() is an extension method
        // that cannot be mocked with Moq
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RecipeChat:SessionExpirationHours"] = "2"
            })
            .Build();

        _service = new ChatService(
            _context,
            _mockRecipeService.Object,
            _mockLLMService.Object,
            configuration,
            _mockHttpContextAccessor.Object,
            _mockLogger.Object, new ModelProfileResolver(configuration));
    }

    [TestCleanup]
    public void Cleanup()
    {
        _context?.Database.EnsureDeleted();
        _context?.Dispose();
        _connection?.Dispose();
    }

    /// <summary>
    /// T070: Unit test - CreateSessionAsync validates recipeId, generates GUIDs, stores snapshot
    /// </summary>
    [TestMethod]
    public async Task CreateSessionAsync_ValidRecipeId_GeneratesGuidsAndStoresSnapshot()
    {
        // Arrange
        int testRecipeId = 1;

        // Act
        var session = await _service!.CreateSessionAsync(testRecipeId, CancellationToken.None);

        // Assert
        session.Should().NotBeNull();
        session.SessionId.Should().NotBeNullOrEmpty();
        session.SessionId.Length.Should().Be(32); // 32-char hex string
        session.SessionToken.Should().NotBeNullOrEmpty();
        session.SessionToken.Length.Should().Be(32);
        session.SessionId.Should().NotBe(session.SessionToken); // Must be different
        session.RecipeId.Should().Be(testRecipeId);
        session.RecipeName.Should().Be("Test Recipe");
        session.Status.Should().Be("active");
        session.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
        session.ExpiresAt.Should().BeCloseTo(DateTime.UtcNow.AddHours(2), TimeSpan.FromSeconds(5));
        session.MessageCount.Should().Be(0);

        // Verify session stored in database
        var storedSession = await _context!.ChatSessions.FindAsync(session.SessionId);
        storedSession.Should().NotBeNull();
        storedSession!.RecipeSnapshot.Should().NotBeNullOrEmpty(); // Recipe snapshot stored as JSON
    }

    /// <summary>
    /// Test: CreateSessionAsync with invalid recipe ID throws exception
    /// </summary>
    [TestMethod]
    public async Task CreateSessionAsync_InvalidRecipeId_ThrowsException()
    {
        // Arrange
        int invalidRecipeId = 999;
        _mockRecipeService!.Setup(s => s.GetAsync(invalidRecipeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((RecipeModel)null!);

        // Act
        Func<Task> act = async () => await _service!.CreateSessionAsync(invalidRecipeId, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// T071: Unit test - SendMessageAsync validates ownership, calls LLM, stores messages
    /// </summary>
    [TestMethod]
    public async Task SendMessageAsync_ValidSessionAndMessage_CallsLLMAndStoresMessages()
    {
        // Arrange: Create session first
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);
        var userMessage = "Can I use butter instead of shortening?";
        var assistantResponse = "Yes, you can substitute butter for shortening.";

        _mockLLMService!.Setup(s => s.GetResponseAsync(
            It.IsAny<int>(),
            userMessage,
            It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(Completion(assistantResponse));

        // Act
        var result = await _service.SendMessageAsync(
            session.SessionId,
            session.SessionToken,
            userMessage,
            CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.MessageId.Should().NotBeNullOrEmpty();
        result.SessionId.Should().Be(session.SessionId);
        result.Role.Should().Be("assistant");
        result.Content.Should().Be(assistantResponse);
        result.Status.Should().Be("delivered");

        // Verify LLM service was called
        _mockLLMService.Verify(s => s.GetResponseAsync(
            session.RecipeId,
            userMessage,
            It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(),
            It.IsAny<CancellationToken>()), Times.Once);

        // Verify both messages stored in database
        var messages = await _context!.ChatMessages
            .Where(m => m.SessionId == session.SessionId)
            .OrderBy(m => m.Timestamp)
            .ToListAsync();

        messages.Should().HaveCount(2);
        messages[0].Role.Should().Be("user");
        messages[0].Content.Should().Be(userMessage);
        messages[1].Role.Should().Be("assistant");
        messages[1].Content.Should().Be(assistantResponse);

        // Verify session stats updated
        var updatedSession = await _context.ChatSessions.FindAsync(session.SessionId);
        updatedSession!.MessageCount.Should().Be(2);
        updatedSession.UpdatedAt.Should().BeAfter(updatedSession.CreatedAt);
    }

    /// <summary>
    /// Test: SendMessageAsync with invalid session token returns unauthorized
    /// </summary>
    [TestMethod]
    public async Task SendMessageAsync_InvalidSessionToken_ThrowsUnauthorizedException()
    {
        // Arrange: Create session
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);
        var wrongToken = Guid.NewGuid().ToString("N");

        // Act
        Func<Task> act = async () => await _service.SendMessageAsync(
            session.SessionId,
            wrongToken,
            "Test message",
            CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    /// <summary>
    /// Test: SendMessageAsync with expired session throws exception
    /// </summary>
    [TestMethod]
    public async Task SendMessageAsync_ExpiredSession_ThrowsException()
    {
        // Arrange: Create expired session directly in database
        var expiredSession = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow.AddHours(-3),
            UpdatedAt = DateTime.UtcNow.AddHours(-3),
            ExpiresAt = DateTime.UtcNow.AddHours(-1), // Expired
            MessageCount = 0
        };

        await _context!.ChatSessions.AddAsync(expiredSession);
        await _context.SaveChangesAsync();

        // Act: Try to send message to expired session
        Func<Task> act = async () => await _service!.SendMessageAsync(
            expiredSession.SessionId,
            expiredSession.SessionToken,
            "Test message",
            CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// Test: SendMessageAsync with deleted session throws exception
    /// </summary>
    [TestMethod]
    public async Task SendMessageAsync_DeletedSession_ThrowsException()
    {
        // Arrange: Create session then mark as deleted
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);
        
        var dbSession = await _context!.ChatSessions.FindAsync(session.SessionId);
        dbSession!.Status = "deleted";
        await _context.SaveChangesAsync();

        // Act
        Func<Task> act = async () => await _service.SendMessageAsync(
            session.SessionId,
            session.SessionToken,
            "Test message",
            CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>
    /// Test: GetSessionAsync retrieves session with message history
    /// </summary>
    [TestMethod]
    public async Task GetSessionAsync_ValidSessionToken_ReturnsSessionWithMessages()
    {
        // Arrange: Create session and send message
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);
        
        _mockLLMService!.Setup(s => s.GetResponseAsync(
            It.IsAny<int>(),
            It.IsAny<string>(),
            It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(Completion("Test response"));

        await _service.SendMessageAsync(session.SessionId, session.SessionToken, "Test message", CancellationToken.None);

        // Act
        var result = await _service.GetSessionAsync(session.SessionId, session.SessionToken, 1, 50, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.SessionId.Should().Be(session.SessionId);
        result.Messages.Should().HaveCount(2); // User + Assistant
    }

    /// <summary>
    /// Test: DeleteSessionAsync soft deletes session
    /// </summary>
    [TestMethod]
    public async Task DeleteSessionAsync_ValidSession_SoftDeletesSession()
    {
        // Arrange: Create session
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);

        // Act
        var result = await _service.DeleteSessionAsync(session.SessionId, session.SessionToken, CancellationToken.None);

        // Assert
        result.Should().BeTrue();

        // Verify session marked as deleted
        var deletedSession = await _context!.ChatSessions.FindAsync(session.SessionId);
        deletedSession.Should().NotBeNull();
        deletedSession!.Status.Should().Be("deleted");
    }

    /// <summary>
    /// Test: RateMessageAsync validates ownership and prevents duplicates
    /// </summary>
    [TestMethod]
    public async Task RateMessageAsync_ValidMessage_SubmitsRating()
    {
        // Arrange: Create session and send message
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);
        
        _mockLLMService!.Setup(s => s.GetResponseAsync(
            It.IsAny<int>(),
            It.IsAny<string>(),
            It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(Completion("Test response"));

        var message = await _service.SendMessageAsync(
            session.SessionId, 
            session.SessionToken, 
            "Test", 
            CancellationToken.None);

        // Act
        var result = await _service.RateMessageAsync(
            session.SessionId,
            message.MessageId,
            session.SessionToken,
            1, // Thumbs up
            "Helpful!",
            "127.0.0.1",
            CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.MessageId.Should().Be(message.MessageId);
        result.Rating.Should().Be(1);
        result.FeedbackText.Should().Be("Helpful!");

        // Verify rating stored in database
        var rating = await _context!.MessageRatings.FirstOrDefaultAsync(r => r.MessageId == message.MessageId);
        rating.Should().NotBeNull();
    }

    /// <summary>
    /// Test: RateMessageAsync prevents duplicate ratings from same IP
    /// </summary>
    [TestMethod]
    public async Task RateMessageAsync_DuplicateRating_ThrowsException()
    {
        // Arrange: Create session, send message, submit rating
        var session = await _service!.CreateSessionAsync(1, CancellationToken.None);
        
        _mockLLMService!.Setup(s => s.GetResponseAsync(
            It.IsAny<int>(),
            It.IsAny<string>(),
            It.IsAny<List<(string Role, string Content)>>(),
            It.IsAny<ResolvedModelSettings>(),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(Completion("Test response"));

        var message = await _service.SendMessageAsync(session.SessionId, session.SessionToken, "Test", CancellationToken.None);
        
        await _service.RateMessageAsync(session.SessionId, message.MessageId, session.SessionToken, 1, "First", "127.0.0.1", CancellationToken.None);

        // Act: Try to rate again from same IP
        Func<Task> act = async () => await _service.RateMessageAsync(session.SessionId, message.MessageId, session.SessionToken, -1, "Second", "127.0.0.1", CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}

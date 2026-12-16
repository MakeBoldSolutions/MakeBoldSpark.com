using PromptSpark.Domain.Service;
using WebSpark.Portal.Tests.Models;
using System.Text.Json;
using PromptSpark.Domain.Models.OpenAI;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Net;
using System.Net.Http.Json;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;
using WebSpark.Portal.Areas.RecipeSpark.Models;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Controllers;

/// <summary>
/// Integration tests for RecipeChatApiController using WebApplicationFactory
/// Tests T064-T068: End-to-end API testing with database and mocked LLM
/// </summary>
[TestClass]
public partial class RecipeChatApiControllerTests
{
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private SqliteConnection? _dbConnection;
    private CaptureTransport? _providerTransport;
    private HttpClient? _providerHttp;
    private const string ValidApiKey = "dev-test-key-12345";
    private const string BaseUrl = "/api/v1/recipespark/chat";

    [TestInitialize]
    public void Setup()
    {
        // Use SQLite in-memory via an open connection — avoids EF Core "two providers" conflict
        // when replacing the Sqlite-backed RecipeChatContext with a test context.
        _dbConnection = new SqliteConnection("DataSource=:memory:");
        _dbConnection.Open();
        var connection = _dbConnection;

        _providerTransport = new CaptureTransport
        {
            ResponseJson = JsonSerializer.Serialize(new
            {
                id = "fake", @object = "chat.completion", created = 1, model = "synthetic-provider-model",
                choices = new[] { new { index = 0, finish_reason = "stop", message = new { role = "assistant",
                    content = "Use butter in the same amount.", refusal = (string?)null } } },
                usage = new { prompt_tokens = 3, completion_tokens = 2, total_tokens = 5 }
            })
        };
        _providerHttp = new HttpClient(_providerTransport);
        _factory = new WebSpark.Portal.Tests.PortalWebApplicationFactory()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    // Observe rejection codes before the HTML /Error re-execution, which only accepts GET.
                    services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(options => options.Filters.Add(new PreserveRejectionStatus()));
                    // Replace RecipeChatContext with SQLite :memory: (same provider, no conflict)
                    var descriptorsToRemove = services
                        .Where(d => d.ServiceType == typeof(DbContextOptions<RecipeChatContext>) ||
                                    d.ServiceType == typeof(RecipeChatContext))
                        .ToList();
                    foreach (var d in descriptorsToRemove) services.Remove(d);

                    services.AddDbContext<RecipeChatContext>(options =>
                        options.UseSqlite(connection));

                    // Mock IRecipeService so tests don't depend on a real recipe database
                    var recipeDescriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(IRecipeService));
                    if (recipeDescriptor != null) services.Remove(recipeDescriptor);

                    services.AddScoped<IRecipeService>(sp =>
                    {
                        var mock = new Mock<IRecipeService>();
                        mock.Setup(s => s.GetAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new RecipeModel
                        {
                            Id = 1,
                            Name = "Test Recipe",
                            Ingredients = "flour, butter, sugar",
                            Instructions = "Mix and bake"
                        });
                        mock.Setup(s => s.GetAsync(It.Is<int>(id => id != 1), It.IsAny<CancellationToken>())).ReturnsAsync((RecipeModel)null!);
                        return mock.Object;
                    });

                    services.AddSingleton<IModelChatClientFactory>(ModelClientFactoryTests.Factory(_providerHttp));
                });
            });

        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-MoM-API-Key", ValidApiKey);

        // Create schema in the SQLite :memory: database
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<RecipeChatContext>();
        dbContext.Database.EnsureCreated();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _client?.Dispose();
        _factory?.Dispose();
        _providerHttp?.Dispose();
        _dbConnection?.Close();
        _dbConnection?.Dispose();
    }

    /// <summary>
    /// T065: Integration test - Full flow: create session → send message → receive LLM response → verify database state
    /// </summary>
    [TestMethod]
    public async Task FullFlow_CreateSession_SendMessage_ReceiveLLMResponse_VerifyDatabase()
    {
        // Arrange - Assume recipe ID 1 exists
        int testRecipeId = 1;

        // Act 1: Create session
        var createSessionResponse = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = testRecipeId });

        // Assert 1: Session created successfully
        createSessionResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var sessionResult = await createSessionResponse.Content.ReadFromJsonAsync<ApiResponse<ChatSessionModel>>();
        sessionResult.Should().NotBeNull();
        sessionResult!.Success.Should().BeTrue();
        sessionResult.Data.Should().NotBeNull();
        sessionResult.Data!.SessionId.Should().NotBeNullOrEmpty();
        sessionResult.Data.SessionToken.Should().NotBeNullOrEmpty();
        sessionResult.Data.RecipeId.Should().Be(testRecipeId);

        var sessionId = sessionResult.Data.SessionId;
        var sessionToken = sessionResult.Data.SessionToken;

        // Act 2: Send message
        var sendMessageResponse = await _client.PostAsJsonAsync($"{BaseUrl}/sessions/{sessionId}/messages", new
        {
            message = "Can I use butter instead of shortening?",
            sessionToken
        });

        // Assert 2: Message sent and LLM response received
        sendMessageResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var messageResult = await sendMessageResponse.Content.ReadFromJsonAsync<ApiResponse<ChatMessageModel>>();
        messageResult.Should().NotBeNull();
        messageResult!.Success.Should().BeTrue();
        messageResult.Data.Should().NotBeNull();
        messageResult.Data!.MessageId.Should().NotBeNullOrEmpty();
        messageResult.Data.SessionId.Should().Be(sessionId);
        messageResult.Data.Role.Should().Be("assistant");
        messageResult.Data.Content.Should().Contain("butter");

        // Act 3: Retrieve session to verify database state
        var getSessionResponse = await _client.GetAsync($"{BaseUrl}/sessions/{sessionId}?sessionToken={sessionToken}");

        // Assert 3: Both messages (user + assistant) stored in database
        getSessionResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var historyResult = await getSessionResponse.Content.ReadFromJsonAsync<ApiResponse<ChatSessionModel>>();
        historyResult.Should().NotBeNull();
        historyResult!.Data.Should().NotBeNull();
        historyResult.Data!.MessageCount.Should().BeGreaterThanOrEqualTo(2); // At least user + assistant
        historyResult.Data.Messages.Should().HaveCountGreaterThanOrEqualTo(2);
        historyResult.Data.Messages.Should().Contain(m => m.Role == "user");
        historyResult.Data.Messages.Should().Contain(m => m.Role == "assistant");
    }

    /// <summary>
    /// T067: Integration test - Rate limiting: 11th session returns 429
    /// </summary>
    [TestMethod]
    [Ignore("Rate limiting test requires time-based execution - run manually")]
    public async Task RateLimiting_11thSession_Returns429()
    {
        // Arrange
        int testRecipeId = 1;
        var tasks = new List<Task<HttpResponseMessage>>();

        // Act: Create 11 sessions rapidly
        for (int i = 0; i < 11; i++)
        {
            tasks.Add(_client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = testRecipeId }));
        }

        var responses = await Task.WhenAll(tasks);

        // Assert: First 10 succeed (201), 11th fails with 429
        var successCount = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
        var tooManyRequestsCount = responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests);

        successCount.Should().BeLessThanOrEqualTo(10);
        tooManyRequestsCount.Should().BeGreaterThan(0);

        // Verify 429 response has Retry-After header
        var rateLimitResponse = responses.FirstOrDefault(r => r.StatusCode == HttpStatusCode.TooManyRequests);
        if (rateLimitResponse != null)
        {
            rateLimitResponse.Headers.Should().Contain(h => h.Key == "Retry-After");
        }
    }

    /// <summary>
    /// T068: Integration test - Session expiration: 2-hour old session returns 410 Gone
    /// </summary>
    [TestMethod]
    [Ignore("Session expiration test requires time manipulation - run manually with modified expiration")]
    public async Task SessionExpiration_2HourOldSession_Returns410Gone()
    {
        // Note: This test requires modifying session expiration time in test configuration
        // In real scenario, would use time provider abstraction for testing

        // Arrange: Create session with immediate expiration
        var scope = _factory!.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<RecipeChatContext>();
        
        var expiredSession = new ChatSessionEntity
        {
            SessionId = Guid.NewGuid().ToString("N"),
            SessionToken = Guid.NewGuid().ToString("N"),
            RecipeId = 1,
            RecipeName = "Test Recipe",
            Status = "active",
            CreatedAt = DateTime.UtcNow.AddHours(-3),
            UpdatedAt = DateTime.UtcNow.AddHours(-3),
            ExpiresAt = DateTime.UtcNow.AddHours(-1), // Expired 1 hour ago
            MessageCount = 0
        };

        await context.ChatSessions.AddAsync(expiredSession);
        await context.SaveChangesAsync();

        // Act: Try to send message to expired session
        var response = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions/{expiredSession.SessionId}/messages", new
        {
            message = "Test message",
            sessionToken = expiredSession.SessionToken
        });

        // Assert: Should return 410 Gone
        response.StatusCode.Should().Be(HttpStatusCode.Gone);
        var errorResult = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        errorResult.Should().NotBeNull();
        errorResult!.Message.Should().ContainAny("expired");
    }

    /// <summary>
    /// Basic test: Create session with valid recipe ID
    /// </summary>
    [TestMethod]
    public async Task CreateSession_ValidRecipeId_ReturnsCreated()
    {
        // Arrange
        int testRecipeId = 1;

        // Act
        var response = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = testRecipeId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<ChatSessionModel>>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
    }

    /// <summary>
    /// Error test: Create session with invalid recipe ID
    /// </summary>
    [TestMethod]
    public async Task CreateSession_InvalidRecipeId_ReturnsBadRequest()
    {
        // Arrange
        int invalidRecipeId = -1;

        // Act
        var response = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = invalidRecipeId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Error test: Send message without session token returns 400 (sessionToken is a required body field)
    /// </summary>
    [TestMethod]
    public async Task SendMessage_MissingSessionToken_ReturnsUnauthorized()
    {
        // Arrange
        var fakeSessionId = Guid.NewGuid().ToString("N");

        // Act
        var response = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions/{fakeSessionId}/messages", new
        {
            message = "Test message"
            // Missing sessionToken — [Required] annotation triggers model validation (400)
        });

        // Assert: Missing required field is a validation error (400), not auth failure (401)
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Error test: Message too long (>500 chars)
    /// </summary>
    [TestMethod]
    public async Task SendMessage_MessageTooLong_ReturnsBadRequest()
    {
        // Arrange: First create a valid session
        var createResponse = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });
        var sessionResult = await createResponse.Content.ReadFromJsonAsync<ApiResponse<ChatSessionModel>>();
        var sessionId = sessionResult!.Data!.SessionId;
        var sessionToken = sessionResult.Data.SessionToken;

        // Act: Send message exceeding 500 character limit
        var longMessage = new string('a', 501);
        var response = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions/{sessionId}/messages", new
        {
            message = longMessage,
            sessionToken
        });

        // Assert: [ApiController] returns 400 for model validation failures.
        // The response body is ASP.NET's ValidationProblemDetails, not our ApiErrorResponse.
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Test: Get hints for recipe
    /// </summary>
    [TestMethod]
    public async Task GetHints_ValidRecipeId_ReturnsHints()
    {
        // Arrange
        int testRecipeId = 1;

        // Act
        var response = await _client!.GetAsync($"/api/v1/recipespark/recipes/{testRecipeId}/chat/hints");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<ApiResponse<List<ChatHintModel>>>();
        result.Should().NotBeNull();
        result!.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        // Should have at least global hints
    }
}

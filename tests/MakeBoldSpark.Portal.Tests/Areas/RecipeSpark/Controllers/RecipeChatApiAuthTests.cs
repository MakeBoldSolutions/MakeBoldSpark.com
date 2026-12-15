using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using WebSpark.Portal.Areas.RecipeSpark.Models;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Controllers;

/// <summary>
/// Integration tests for API Key authentication middleware
/// Test T066: API Key validation (missing key returns 401, invalid key returns 401, valid key succeeds)
/// </summary>
[TestClass]
public class RecipeChatApiAuthTests
{
    private WebApplicationFactory<Program>? _factory;
    private const string ValidApiKey = "dev-test-key-12345";
    private const string InvalidApiKey = "invalid-key-xxxxx";
    private const string BaseUrl = "/api/v1/recipespark/chat";

    [TestInitialize]
    public void Setup()
    {
        _factory = new WebSpark.Portal.Tests.PortalWebApplicationFactory();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _factory?.Dispose();
    }

    /// <summary>
    /// Test: Request without API Key header returns 401 Unauthorized
    /// </summary>
    [TestMethod]
    public async Task ApiKeyAuth_MissingKey_Returns401()
    {
        // Arrange
        var client = _factory!.CreateClient();
        // No X-MoM-API-Key header added

        // Act
        var response = await client.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var errorResult = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        errorResult.Should().NotBeNull();
        errorResult!.Message.Should().ContainAny("API Key", "api key");
    }

    /// <summary>
    /// Test: Request with invalid API Key returns 401 Unauthorized
    /// </summary>
    [TestMethod]
    public async Task ApiKeyAuth_InvalidKey_Returns401()
    {
        // Arrange
        var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Add("X-MoM-API-Key", InvalidApiKey);

        // Act
        var response = await client.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var errorResult = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        errorResult.Should().NotBeNull();
        errorResult!.Message.Should().ContainAny("Invalid", "invalid");
    }

    /// <summary>
    /// Test: Request with valid API Key succeeds
    /// </summary>
    [TestMethod]
    public async Task ApiKeyAuth_ValidKey_Succeeds()
    {
        // Arrange
        var client = _factory!.CreateClient();
        client.DefaultRequestHeaders.Add("X-MoM-API-Key", ValidApiKey);

        // Act
        var response = await client.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });

        // Assert
        // Should not be 401 (may be 201 Created or other valid status)
        response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Test: API Key validation applies to all endpoints
    /// </summary>
    [TestMethod]
    public async Task ApiKeyAuth_AppliedToAllEndpoints_Returns401()
    {
        // Arrange
        var client = _factory!.CreateClient();
        var fakeSessionId = Guid.NewGuid().ToString("N");

        // Act 1: POST /sessions
        var createSessionResponse = await client.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });
        
        // Act 2: POST /sessions/{id}/messages
        var sendMessageResponse = await client.PostAsJsonAsync($"{BaseUrl}/sessions/{fakeSessionId}/messages", new
        {
            message = "Test",
            sessionToken = "fake"
        });

        // Act 3: GET /sessions/{id}
        var getSessionResponse = await client.GetAsync($"{BaseUrl}/sessions/{fakeSessionId}?sessionToken=fake");

        // Act 4: GET /recipes/{id}/chat/hints
        var getHintsResponse = await client.GetAsync($"/api/v1/recipespark/recipes/1/chat/hints");

        // Assert: All should return 401
        createSessionResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        sendMessageResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        getSessionResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        getHintsResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>
    /// Test: Expired API Key returns 401
    /// </summary>
    [TestMethod]
    [Ignore("Requires configuration with expired key - test manually")]
    public async Task ApiKeyAuth_ExpiredKey_Returns401()
    {
        // Arrange: Would need to configure an expired key in appsettings
        var client = _factory!.CreateClient();
        var expiredKey = "expired-test-key";
        client.DefaultRequestHeaders.Add("X-MoM-API-Key", expiredKey);

        // Act
        var response = await client.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var errorResult = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        errorResult.Should().NotBeNull();
        errorResult!.Message.Should().ContainAny("expired", "Expired");
    }

    /// <summary>
    /// Test: Inactive API Key returns 401
    /// </summary>
    [TestMethod]
    [Ignore("Requires configuration with inactive key - test manually")]
    public async Task ApiKeyAuth_InactiveKey_Returns401()
    {
        // Arrange: Would need to configure an inactive key in appsettings
        var client = _factory!.CreateClient();
        var inactiveKey = "inactive-test-key";
        client.DefaultRequestHeaders.Add("X-MoM-API-Key", inactiveKey);

        // Act
        var response = await client.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

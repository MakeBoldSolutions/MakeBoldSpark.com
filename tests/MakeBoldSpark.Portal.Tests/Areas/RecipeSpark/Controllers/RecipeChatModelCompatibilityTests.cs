using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Models;

namespace WebSpark.Portal.Tests.Areas.RecipeSpark.Controllers;

public partial class RecipeChatApiControllerTests
{
    private sealed class PreserveRejectionStatus : Microsoft.AspNetCore.Mvc.Filters.IAuthorizationFilter, Microsoft.AspNetCore.Mvc.Filters.IOrderedFilter
    {
        public int Order => int.MinValue;
        public void OnAuthorization(Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext context)
        {
            var feature = context.HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>();
            if (feature != null) feature.Enabled = false;
        }
    }
    [TestMethod]
    public async Task RealApi_PersistsActualProviderMetadataAndUsesConfiguredWireModel()
    {
        using var created = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });
        var session = (await created.Content.ReadFromJsonAsync<ApiResponse<ChatSessionModel>>())!.Data!;
        using var sent = await _client.PostAsJsonAsync($"{BaseUrl}/sessions/{session.SessionId}/messages",
            new { message = "Synthetic question", sessionToken = session.SessionToken });
        sent.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = (await sent.Content.ReadFromJsonAsync<ApiResponse<ChatMessageModel>>())!.Data!;
        using var wire = JsonDocument.Parse(_providerTransport!.Body!);
        using var metadata = JsonDocument.Parse(JsonSerializer.Serialize(result.Metadata));
        metadata.RootElement.GetProperty("requested_model").GetString().Should().Be(wire.RootElement.GetProperty("model").GetString());
        metadata.RootElement.GetProperty("model").GetString().Should().Be("synthetic-provider-model");
        metadata.RootElement.GetProperty("token_count_source").GetString().Should().Be("Provider");
        metadata.RootElement.GetProperty("total_tokens").GetInt32().Should().Be(5);
        metadata.RootElement.TryGetProperty("reasoning_effort", out _).Should().BeFalse();
        using var scope = _factory!.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<RecipeChatContext>().ChatMessages.SingleAsync(x => x.Role == "assistant");
        stored.Metadata.Should().Contain("synthetic-provider-model");
        _providerTransport.Attempts.Should().Be(1);
    }

    [TestMethod]
    public async Task RatePolicy_PreservesTenSessionLimitWithoutTimeBasedWaitOrParallelDatabaseAccess()
    {
        for (var i = 0; i < 10; i++)
        {
            using var response = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });
            response.StatusCode.Should().Be(HttpStatusCode.Created);
        }
        using var rejected = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });
        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        using var scope = _factory!.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<RecipeChatContext>().ChatSessions.CountAsync()).Should().Be(10);
        _providerTransport!.Attempts.Should().Be(0);
    }

    [TestMethod]
    public async Task EnhancedChat_AnonymousCannotExecuteModels()
    {
        using var health = await _client!.GetAsync("/PromptSpark/EnhancedChat/health");
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        using var anonymous = _factory!.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        using var post = await anonymous.PostAsync("/promptspark/enhancedchat/sendmessage",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["Message"] = "Synthetic" }));
        post.StatusCode.Should().Be(HttpStatusCode.Redirect);
        _providerTransport!.Attempts.Should().Be(0);
    }

    [TestMethod]
    public async Task ExpiredSession_RejectsMessageBeforeProviderCall()
    {
        using var created = await _client!.PostAsJsonAsync($"{BaseUrl}/sessions", new { recipeId = 1 });
        var session = (await created.Content.ReadFromJsonAsync<ApiResponse<ChatSessionModel>>())!.Data!;
        using (var scope = _factory!.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<RecipeChatContext>();
            (await context.ChatSessions.SingleAsync()).ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await context.SaveChangesAsync();
        }
        using var sent = await _client.PostAsJsonAsync($"{BaseUrl}/sessions/{session.SessionId}/messages",
            new { message = "Synthetic", sessionToken = session.SessionToken });
        sent.StatusCode.Should().Be(HttpStatusCode.Gone);
        _providerTransport!.Attempts.Should().Be(0);
    }
}

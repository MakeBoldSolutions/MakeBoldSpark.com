using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Json;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data.Entities;
using WebSpark.Portal.Areas.RecipeSpark.Models;
using MakeBoldSpark.Recipe.Interfaces;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

/// <summary>
/// Service for Recipe Chat operations
/// </summary>
public class ChatService : IChatService
{
    private readonly IModelProfileResolver _modelResolver;
    private readonly RecipeChatContext _context;
    private readonly IRecipeService _recipeService;
    private readonly IRecipeChatLLMService _llmService;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<ChatService> _logger;

    public ChatService(
        RecipeChatContext context,
        IRecipeService recipeService,
        IRecipeChatLLMService llmService,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor,
        ILogger<ChatService> logger,
        IModelProfileResolver modelResolver)
    {
        _modelResolver = modelResolver;
        _context = context;
        _recipeService = recipeService;
        _llmService = llmService;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<ChatSessionModel> CreateSessionAsync(int recipeId, CancellationToken cancellationToken = default)
    {
        // Validate recipe exists
        var recipe = await _recipeService.GetAsync(recipeId, cancellationToken);
        if (recipe == null)
        {
            throw new InvalidOperationException($"Recipe with ID {recipeId} not found");
        }

        // Generate cryptographically secure session ID and token
        var sessionId = GenerateSecureId();
        var sessionToken = GenerateSecureId();

        // Get session expiration hours from configuration
        var expirationHours = _configuration.GetValue<int?>("RecipeChat:SessionExpirationHours") ?? 2;

        var now = DateTime.UtcNow;
        var session = new ChatSessionEntity
        {
            SessionId = sessionId,
            SessionToken = sessionToken,
            RecipeId = recipeId,
            RecipeName = recipe.Name ?? "Unknown Recipe",
            Status = "active",
            CreatedAt = now,
            UpdatedAt = now,
            ExpiresAt = now.AddHours(expirationHours),
            MessageCount = 0,
            IpAddress = GetClientIpAddress(),
            RecipeSnapshot = JsonSerializer.Serialize(recipe)
        };

        await _context.ChatSessions.AddAsync(session, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created chat session {SessionId} for recipe {RecipeId}", sessionId, recipeId);

        return MapToModel(session);
    }

    public async Task<ChatMessageModel> SendMessageAsync(
        string sessionId,
        string sessionToken,
        string message,
        CancellationToken cancellationToken = default)
    {
        var settings = _modelResolver.Resolve(ModelProfiles.RecipeChat);
        using var deadline = ResolvedModelSettings.CreateDeadline(cancellationToken);
        cancellationToken = deadline.Token;
        // Validate session ownership and status
        var session = await GetAndValidateSessionAsync(sessionId, sessionToken, cancellationToken);

        // Store user message
        var userMessageEntity = new ChatMessageEntity
        {
            MessageId = GenerateSecureId(),
            SessionId = sessionId,
            Role = "user",
            Content = message,
            Timestamp = DateTime.UtcNow,
            Status = "delivered"
        };

        await _context.ChatMessages.AddAsync(userMessageEntity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        // Get conversation history for LLM context
        var history = await _context.ChatMessages
            .Where(m => m.SessionId == sessionId)
            .OrderBy(m => m.Timestamp)
            .Select(m => ValueTuple.Create(m.Role, m.Content))
            .ToListAsync(cancellationToken);

        // Remove the just-added user message from history (will be added by LLM service)
        history = history.Take(history.Count - 1).ToList();

        // Call LLM service
        var startTime = DateTime.UtcNow;
        RecipeChatCompletionResult assistantResponse;
        try
        {
            assistantResponse = await _llmService.GetResponseAsync(
                session.RecipeId,
                message,
                history,
                settings,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(assistantResponse.Content) ||
                (assistantResponse.FinishReason != null && !string.Equals(assistantResponse.FinishReason, "stop", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Completion is incomplete.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            try { _logger.LogWarning("LLM service failed for session {SessionId} ({FailureType})", sessionId, ex.GetType().Name); } catch { }

            // Store error message
            var errorMessageEntity = new ChatMessageEntity
            {
                MessageId = GenerateSecureId(),
                SessionId = sessionId,
                Role = "assistant",
                Content = "I'm having trouble responding right now. Please try again in a moment.",
                Timestamp = DateTime.UtcNow,
                Status = "error",
                Metadata = JsonSerializer.Serialize(new Dictionary<string, object>
                {
                    ["error"] = "ProviderUnavailable",
                    ["timestamp"] = DateTime.UtcNow
                })
            };

            await _context.ChatMessages.AddAsync(errorMessageEntity, cancellationToken);
            
            // Update session stats
            session.MessageCount += 2; // User + error message
            session.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            return MapToMessageModel(errorMessageEntity);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(assistantResponse.Content)) throw new InvalidOperationException("Completion content unavailable.");
        var assistantMessageEntity = new ChatMessageEntity
        {
            MessageId = GenerateSecureId(), SessionId = sessionId, Role = "assistant", Content = assistantResponse.Content,
            Timestamp = DateTime.UtcNow, Status = "delivered",
            TokenCount = assistantResponse.Usage?.CompletionTokens ?? EstimateTokenCount(assistantResponse.Content),
            Metadata = JsonSerializer.Serialize(CompletionMetadata(assistantResponse))
        };

        var originalCount = session.MessageCount;
        var originalUpdated = session.UpdatedAt;
        try
        {
            await _context.ChatMessages.AddAsync(assistantMessageEntity, cancellationToken);
            session.MessageCount += 2;
            session.UpdatedAt = DateTime.UtcNow;
            cancellationToken.ThrowIfCancellationRequested();
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            _context.Entry(assistantMessageEntity).State = EntityState.Detached;
            session.Messages.Remove(assistantMessageEntity);
            session.MessageCount = originalCount;
            session.UpdatedAt = originalUpdated;
            throw;
        }

        try
        {
            _logger.LogInformation("Model completion {SessionId} requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs} usage {UsageSource} tokens {TotalTokens}",
                sessionId, assistantResponse.RequestedModel, assistantResponse.ProviderModel, settings.ReasoningEffort,
                assistantResponse.ElapsedMilliseconds, assistantResponse.Usage == null ? "Estimated" : "Provider", assistantResponse.Usage?.TotalTokens);
        }
        catch { /* Telemetry failure cannot turn a committed completion into a business failure. */ }

        return MapToMessageModel(assistantMessageEntity);
    }

    public async Task<ChatSessionModel?> GetSessionAsync(
        string sessionId,
        string sessionToken,
        int pageNumber = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var session = await _context.ChatSessions
            .AsNoTracking()
            .Where(s => s.SessionId == sessionId && s.SessionToken == sessionToken)
            .FirstOrDefaultAsync(cancellationToken);

        if (session == null)
        {
            return null;
        }

        // Check if session has expired
        if (session.ExpiresAt < DateTime.UtcNow)
        {
            return null; // Return null for expired sessions (handled as 410 Gone in controller)
        }

        // Get paginated messages
        var messages = await _context.ChatMessages
            .AsNoTracking()
            .Where(m => m.SessionId == sessionId)
            .OrderBy(m => m.Timestamp)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var model = MapToModel(session);
        model.Messages = messages.Select(MapToMessageModel).ToList();

        return model;
    }

    public async Task<bool> DeleteSessionAsync(
        string sessionId,
        string sessionToken,
        CancellationToken cancellationToken = default)
    {
        var session = await _context.ChatSessions
            .Where(s => s.SessionId == sessionId && s.SessionToken == sessionToken)
            .FirstOrDefaultAsync(cancellationToken);

        if (session == null)
        {
            return false;
        }

        // Soft delete - mark as deleted
        session.Status = "deleted";
        session.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted session {SessionId}", sessionId);

        return true;
    }

    public async Task<MessageRatingModel> RateMessageAsync(
        string sessionId,
        string messageId,
        string sessionToken,
        int rating,
        string? feedbackText,
        string ipAddress,
        CancellationToken cancellationToken = default)
    {
        // Validate session ownership
        var session = await GetAndValidateSessionAsync(sessionId, sessionToken, cancellationToken);

        // Validate message belongs to session
        var message = await _context.ChatMessages
            .Where(m => m.MessageId == messageId && m.SessionId == sessionId)
            .FirstOrDefaultAsync(cancellationToken);

        if (message == null)
        {
            throw new InvalidOperationException("Message not found in this session");
        }

        // Check for duplicate rating (same message + IP)
        var existingRating = await _context.MessageRatings
            .Where(r => r.MessageId == messageId && r.IpAddress == ipAddress)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingRating != null)
        {
            throw new InvalidOperationException("You have already rated this message");
        }

        // Create rating
        var ratingEntity = new MessageRatingEntity
        {
            MessageId = messageId,
            SessionId = sessionId,
            Rating = rating,
            FeedbackText = feedbackText,
            Timestamp = DateTime.UtcNow,
            IpAddress = ipAddress
        };

        await _context.MessageRatings.AddAsync(ratingEntity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rated message {MessageId} with {Rating}", messageId, rating);

        return MapToRatingModel(ratingEntity);
    }

    private static Dictionary<string, object?> CompletionMetadata(RecipeChatCompletionResult result)
    {
        var providerKnown = !string.IsNullOrWhiteSpace(result.ProviderModel);
        var values = new Dictionary<string, object?>
        {
            ["model"] = providerKnown ? result.ProviderModel : result.RequestedModel,
            ["requested_model"] = result.RequestedModel,
            ["model_source"] = providerKnown ? "Provider" : "RequestedFallback",
            ["effective_reasoning_effort"] = result.EffectiveSettings.ReasoningEffort,
            ["token_count_source"] = result.Usage == null ? "Estimated" : "Provider",
            ["prompt_tokens"] = result.Usage?.PromptTokens,
            ["completion_tokens"] = result.Usage?.CompletionTokens,
            ["total_tokens"] = result.Usage?.TotalTokens,
            ["latency_ms"] = result.ElapsedMilliseconds,
            ["temperature"] = result.EffectiveSettings.Temperature
        };
        if (providerKnown) values["provider_model"] = result.ProviderModel;
        return values;
    }

    // Helper methods

    private async Task<ChatSessionEntity> GetAndValidateSessionAsync(
        string sessionId,
        string sessionToken,
        CancellationToken cancellationToken)
    {
        var session = await _context.ChatSessions
            .Where(s => s.SessionId == sessionId && s.SessionToken == sessionToken)
            .FirstOrDefaultAsync(cancellationToken);

        if (session == null)
        {
            throw new UnauthorizedAccessException("Invalid session or session token");
        }

        if (session.Status == "deleted")
        {
            throw new InvalidOperationException("SESSION_NOT_FOUND");
        }

        if (session.ExpiresAt < DateTime.UtcNow)
        {
            throw new InvalidOperationException("SESSION_EXPIRED");
        }

        return session;
    }

    private string GenerateSecureId()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    }

    private string GetClientIpAddress()
    {
        var context = _httpContextAccessor.HttpContext;
        if (context == null) return "unknown";

        var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrEmpty(forwardedFor))
        {
            return forwardedFor.Split(',')[0].Trim();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    private int EstimateTokenCount(string text)
    {
        // Rough estimation: ~4 characters per token
        return text.Length / 4;
    }

    private ChatSessionModel MapToModel(ChatSessionEntity entity)
    {
        return new ChatSessionModel
        {
            SessionId = entity.SessionId,
            SessionToken = entity.SessionToken,
            RecipeId = entity.RecipeId,
            RecipeName = entity.RecipeName,
            Status = entity.Status,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
            ExpiresAt = entity.ExpiresAt,
            MessageCount = entity.MessageCount
        };
    }

    private ChatMessageModel MapToMessageModel(ChatMessageEntity entity)
    {
        Dictionary<string, object>? metadata = null;
        if (!string.IsNullOrEmpty(entity.Metadata))
        {
            try
            {
                metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(entity.Metadata);
            }
            catch
            {
                // Ignore deserialization errors
            }
        }

        return new ChatMessageModel
        {
            MessageId = entity.MessageId,
            SessionId = entity.SessionId,
            Role = entity.Role,
            Content = entity.Content,
            Timestamp = entity.Timestamp,
            Status = entity.Status,
            Metadata = metadata
        };
    }

    private MessageRatingModel MapToRatingModel(MessageRatingEntity entity)
    {
        return new MessageRatingModel
        {
            RatingId = entity.RatingId,
            MessageId = entity.MessageId,
            SessionId = entity.SessionId,
            Rating = entity.Rating,
            FeedbackText = entity.FeedbackText,
            Timestamp = entity.Timestamp
        };
    }
}

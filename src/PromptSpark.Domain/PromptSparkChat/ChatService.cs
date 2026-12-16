using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel.ChatCompletion;
using System.Text;
namespace PromptSpark.Domain.PromptSparkChat;

public interface IChatService
{
    Task<string> GenerateBotResponse(ChatHistory chatHistory, CancellationToken cancellationToken = default);
    Task EngageChatAgent(ChatHistory chatHistory, string conversationId, IClientProxy clients, CancellationToken cancellationToken);
}

public class ChatService : IChatService
{
    private readonly IModelChatClientFactory _clients;
    private readonly IModelProfileResolver _resolver;
    private readonly ILogger<ChatService> _logger;

    public ChatService(IModelChatClientFactory clients, IModelProfileResolver resolver, ILogger<ChatService> logger)
    {
        _clients = clients;
        _resolver = resolver;
        _logger = logger;
    }

    public async Task<string> GenerateBotResponse(ChatHistory chatHistory, CancellationToken cancellationToken = default)
    {
        var settings = _resolver.Resolve(ModelProfiles.PromptSparkChat);
        using var deadline = ResolvedModelSettings.CreateDeadline(cancellationToken);
        cancellationToken = deadline.Token;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string? providerModel = null;
        OpenAI.Chat.ChatTokenUsage? providerUsage = null;
        OpenAI.Chat.ChatFinishReason? finishReason = null;
        var sawProviderUpdate = false;
        var refused = false;
        var response = new StringBuilder();

        try
        {
            await foreach (var content in _clients.GetChatClient(settings).GetStreamingChatMessageContentsAsync(chatHistory,
                OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (content.InnerContent is OpenAI.Chat.StreamingChatCompletionUpdate native)
                {
                    sawProviderUpdate = true;
                    if (!string.IsNullOrWhiteSpace(native.Model)) providerModel = native.Model;
                    if (native.Usage != null) providerUsage = native.Usage;
                    if (native.FinishReason != null) finishReason = native.FinishReason;
                    refused |= !string.IsNullOrEmpty(native.RefusalUpdate);
                }
                if (content?.Content != null)
                {
                    response.Append(content.Content);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating bot response.");
            throw;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (refused || (sawProviderUpdate && finishReason != OpenAI.Chat.ChatFinishReason.Stop))
            throw new InvalidOperationException("Stream ended without complete output.");
        try { _logger.LogInformation("Stream requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs} usage {UsageSource} tokens {TotalTokens} prompt {PromptTokens} completion {CompletionTokens}",
            settings.RequestedModel, providerModel, settings.ReasoningEffort, watch.ElapsedMilliseconds,
            providerUsage == null ? "Unavailable" : "Provider", providerUsage?.TotalTokenCount, providerUsage?.InputTokenCount, providerUsage?.OutputTokenCount); } catch { }
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(response.ToString())) throw new InvalidOperationException("Empty stream output.");
        return response.ToString();
    }

    public async Task EngageChatAgent(ChatHistory chatHistory, string conversationId, IClientProxy clients, CancellationToken cancellationToken)
    {
        var settings = _resolver.Resolve(ModelProfiles.PromptSparkChat);
        using var deadline = ResolvedModelSettings.CreateDeadline(cancellationToken);
        cancellationToken = deadline.Token;
        if (chatHistory == null) throw new ArgumentNullException(nameof(chatHistory));
        if (clients == null) throw new ArgumentNullException(nameof(clients));
        if (string.IsNullOrEmpty(conversationId)) throw new ArgumentException("Conversation ID cannot be null or empty.", nameof(conversationId));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        string? providerModel = null;
        OpenAI.Chat.ChatTokenUsage? usage = null;
        OpenAI.Chat.ChatFinishReason? finishReason = null;
        var sawProvider = false;
        var refused = false;
        var output = new StringBuilder();
        try
        {
            await foreach (var response in _clients.GetChatClient(settings).GetStreamingChatMessageContentsAsync(chatHistory,
                OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (response.InnerContent is OpenAI.Chat.StreamingChatCompletionUpdate native)
                {
                    sawProvider = true;
                    if (!string.IsNullOrWhiteSpace(native.Model)) providerModel = native.Model;
                    if (native.Usage != null) usage = native.Usage;
                    if (native.FinishReason != null) finishReason = native.FinishReason;
                    refused |= !string.IsNullOrEmpty(native.RefusalUpdate);
                }
                if (!string.IsNullOrEmpty(response.Content))
                {
                    output.Append(response.Content);
                    await clients.SendAsync("ReceiveMessage", "PromptSpark", response.Content, conversationId, cancellationToken: cancellationToken);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (refused || string.IsNullOrWhiteSpace(output.ToString()) || (sawProvider && finishReason != OpenAI.Chat.ChatFinishReason.Stop))
                throw new InvalidOperationException("Stream ended without complete output.");
            try { _logger.LogInformation("Stream {ConversationId} requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs} usage {UsageSource} tokens {TotalTokens}",
                conversationId, settings.RequestedModel, providerModel, settings.ReasoningEffort, watch.ElapsedMilliseconds,
                usage == null ? "Unavailable" : "Provider", usage?.TotalTokenCount); } catch { }
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            try { _logger.LogWarning("Chat stream failed ({FailureType})", ex.GetType().Name); } catch { }
            await clients.SendAsync("ReceiveMessage", "PromptSpark", "An error occurred while processing your request.", cancellationToken: cancellationToken);
        }
    }
}

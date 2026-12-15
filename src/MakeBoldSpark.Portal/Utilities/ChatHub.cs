using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;
using Microsoft.AspNetCore.SignalR;
using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Service;
using System.Collections.Concurrent;
using System.Globalization;

namespace WebSpark.Portal.Utilities;

public class ChatHub : Hub
{
    private readonly ILogger<ChatHub> _logger;
    private readonly IGPTDefinitionService _gptDefinitionService;
    private readonly IModelChatClientFactory _modelClients;
    private readonly IModelProfileResolver _modelResolver;
    private readonly IConfiguration _configuration;
    private readonly IConversationLogService _conversationLogService;

    public ChatHub(
        ILogger<ChatHub> logger,
        IGPTDefinitionService gptDefinitionService,
        IModelChatClientFactory modelClients,
        IModelProfileResolver modelResolver,
    IConfiguration configuration,
    IConversationLogService conversationLogService)
    {
        _logger = logger;
        _gptDefinitionService = gptDefinitionService;
        _modelClients = modelClients;
        _modelResolver = modelResolver;
        _configuration = configuration;
        _conversationLogService = conversationLogService;
    }

    public class ChatEntry
    {
        public DateTime Timestamp { get; set; }
        public string User { get; set; } = string.Empty;
        public string UserMessage { get; set; } = string.Empty;
        public string BotResponse { get; set; } = string.Empty;
    }

    // Example LogEntry class; ensure this is defined in your project.
    public class LogEntry
    {
        public string ConversationId { get; set; } = string.Empty;
        public string Timestamp { get; set; } = string.Empty;
        public string Sender { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string DefinitionName { get; set; } = string.Empty;
    }

    private static readonly ConcurrentDictionary<string, List<ChatEntry>> ChatHistoryCache = new();

    private static readonly object AnonymousHistory = new();

    /// <summary>
    /// Demo-site visitors are anonymous, so the connection owns their conversations. Two visitors who send
    /// the same conversation ID stay separate.
    /// </summary>
    private string Owner => Context.UserIdentifier ?? $"anonymous:{Context.ConnectionId}";

    public async Task SendMessage(string user, string message, string? conversationId = null, string variantName = "helpful")
    {
        _logger.LogInformation("SignalR SendMessage {ConversationId} variant {VariantName}", conversationId, variantName);

        // Validate parameters
        if (string.IsNullOrWhiteSpace(user) || user.Length > 100 || string.IsNullOrWhiteSpace(message) || message.Length > 8000)
        {
            _logger.LogWarning("Invalid parameters: user or message is empty");
            await Clients.Caller.SendAsync("ReceiveMessage", "System", 
                "<p class='text-danger'>Invalid message parameters.</p>", 
                conversationId ?? Context.ConnectionId, 
                $"error-{Guid.NewGuid()}", 
                false);
            return;
        }

        // Use connection ID if conversationId not provided
        if (string.IsNullOrEmpty(conversationId))
        {
            conversationId = Context.ConnectionId;
        }

        _logger.LogInformation("Processing message for conversation: {ConversationId}", conversationId);

        var ownedId = PromptSpark.Domain.PromptSparkChat.ConversationOwnership.Scope(Owner, conversationId);
        // Add connection to the conversation group
        await Groups.AddToGroupAsync(Context.ConnectionId, ownedId);

        try
        {
            var definitions = await _gptDefinitionService.GetDefinitionsAsync();
            var definition = definitions.FirstOrDefault(x => x.Name == variantName) ?? new DefinitionDto { Prompt = "You are a general GPT for conversation" };
            var settings = _modelResolver.Resolve(ModelProfiles.For(definition), definition);
            using var deadline = ResolvedModelSettings.CreateDeadline(Context.ConnectionAborted);
            var operationToken = deadline.Token;

            // Retrieve or create chat history for this conversation
            if (!ChatHistoryCache.TryGetValue(ownedId, out List<ChatEntry>? chatHistoryList))
            {
                chatHistoryList = new List<ChatEntry>();
                ChatHistoryCache[ownedId] = chatHistoryList;
                if (Context.UserIdentifier is null) Context.Items[ownedId] = AnonymousHistory;
                _logger.LogInformation("Created new chat history for conversation: {ConversationId}", conversationId);
            }

            var timestamp = DateTime.Now;

            // Generate message ID for client tracking
            string messageId = $"user-msg-{Guid.NewGuid()}";        

            // Prepare the chat history for generating the bot response
            var systemPrompt = definition.Prompt;

            var chatHistory = new ChatHistory();
            chatHistory.AddSystemMessage(systemPrompt);
            
            // Add existing conversation history
            lock (chatHistoryList)
            {
                foreach (var chatEntry in chatHistoryList.TakeLast(12))
                {
                    chatHistory.AddUserMessage(chatEntry.UserMessage);
                    chatHistory.AddAssistantMessage(chatEntry.BotResponse);
                }
            }
            
            chatHistory.AddUserMessage(message);

            _logger.LogInformation("Generating bot response for conversation: {ConversationId}", conversationId);

            // Generate the bot response with streaming
            var botResponse = await GenerateStreamingBotResponse(chatHistory, conversationId, ownedId, variantName, settings, operationToken);
            operationToken.ThrowIfCancellationRequested();

            // Create the chat entry and add it thread-safely
            var newChatEntry = new ChatEntry
            {
                Timestamp = timestamp,
                User = user,
                UserMessage = message,
                BotResponse = botResponse
            };
            
            lock (chatHistoryList)
            {
                operationToken.ThrowIfCancellationRequested();
                chatHistoryList.Add(newChatEntry);
                if (chatHistoryList.Count > 12) chatHistoryList.RemoveRange(0, chatHistoryList.Count - 12);
            }

            // Log the conversation
            await _conversationLogService.EnqueueAsync(new ConversationLogEntry(conversationId, user, Sanitize(message), variantName, DateTime.UtcNow));
            await _conversationLogService.EnqueueAsync(new ConversationLogEntry(conversationId, variantName, Sanitize(botResponse), variantName, DateTime.UtcNow));

            _logger.LogInformation("Successfully processed message for conversation: {ConversationId}", conversationId);
        }
        catch (OperationCanceledException) { throw; }
        catch (ProviderBudgetExceededException limit)
        {
            _logger.LogWarning("Chat refused by the execution budget for conversation: {ConversationId}", conversationId);
            await Clients.Group(ownedId).SendAsync("ReceiveMessage", "System",
                $"<p class='text-danger'>{limit.Message}</p>", conversationId, $"error-{Guid.NewGuid()}", false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing message for conversation: {ConversationId}", conversationId);
            await Clients.Group(ownedId).SendAsync("ReceiveMessage", "System", 
                "<p class='text-danger'>An error occurred while processing your message.</p>",
                conversationId, 
                $"error-{Guid.NewGuid()}", 
                false);
        }
    }

    private async Task<string> GenerateStreamingBotResponse(ChatHistory chatHistory, string conversationId, string groupName, string variantName, ResolvedModelSettings settings, CancellationToken operationToken)
    {
        var buffer = new StringBuilder();
        var message = new StringBuilder();
        var fullResponse = new StringBuilder();
        bool isJsonMode = false;
        int jsonBraceCount = 0;
        string currentMessageId = $"msg-{Guid.NewGuid()}";
    
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string? providerModel = null;
        OpenAI.Chat.ChatTokenUsage? providerUsage = null;
        OpenAI.Chat.ChatFinishReason? finishReason = null;
        var sawProviderUpdate = false;
        var refused = false;
        _logger.LogInformation("Starting streaming response generation for conversation: {ConversationId}", conversationId);
    
        try
        {
            await foreach (var response in _modelClients.GetChatClient(settings).GetStreamingChatMessageContentsAsync(chatHistory,
                OpenAIRequestSettingsBuilder.BuildSemanticKernel(settings), cancellationToken: operationToken))
            {
                operationToken.ThrowIfCancellationRequested();
                if (response.InnerContent is OpenAI.Chat.StreamingChatCompletionUpdate native)
                {
                    sawProviderUpdate = true;
                    if (!string.IsNullOrWhiteSpace(native.Model)) providerModel = native.Model;
                    if (native.Usage != null) providerUsage = native.Usage;
                    if (native.FinishReason != null) finishReason = native.FinishReason;
                    refused |= !string.IsNullOrEmpty(native.RefusalUpdate);
                }
                if (response?.Content != null)
                {
                    var content = response.Content;
                    fullResponse.Append(content);
    
                    // Check if we're entering JSON mode
                    if (!isJsonMode && content.TrimStart().StartsWith("{"))
                    {
                        isJsonMode = true;
                        jsonBraceCount = 0;
                        _logger.LogInformation("Entering JSON mode for message: {MessageId}", currentMessageId);
                    }
    
                    if (isJsonMode)
                    {
                        // Track open and close braces to detect end of JSON
                        foreach (var ch in content)
                        {
                            if (ch == '{') jsonBraceCount++;
                            if (ch == '}') jsonBraceCount--;
                        }
    
                        message.Append(content);
    
                        // Check if JSON has ended
                        if (jsonBraceCount == 0)
                        {
                            // Send final accumulated JSON
                            var finalJson = message.ToString().Trim();
                            await Clients.Group(groupName).SendAsync("ReceiveMessage", variantName, finalJson, conversationId, currentMessageId, false, cancellationToken: operationToken);
                            _logger.LogInformation("Sent complete JSON response for conversation: {ConversationId}", conversationId);
    
                            buffer.Clear();
                            message.Clear();
                            isJsonMode = false;
                        }
    
                        continue; // Don't emit partial JSON chunks
                    }
    
                    // If not in JSON mode, stream response as normal
                    buffer.Append(content);
    
                    if (content.Contains('\n') || buffer.Length > 100)
                    {
                        var contentToSend = buffer.ToString();
                        await Clients.Group(groupName).SendAsync("ReceiveMessage", variantName, contentToSend, conversationId, currentMessageId, true, cancellationToken: operationToken);
                        message.Append(contentToSend);
                        buffer.Clear();
                    }
                }
            }
    
            // Send any non-JSON remaining buffer content
            if (!isJsonMode && buffer.Length > 0)
            {
                var remainingContent = buffer.ToString();
                await Clients.Group(groupName).SendAsync("ReceiveMessage", variantName, remainingContent, conversationId, currentMessageId, true, cancellationToken: operationToken);
                message.Append(remainingContent);
                _logger.LogInformation("Sent final chunk for conversation: {ConversationId}", conversationId);
            }
        }
        catch { throw; }
        operationToken.ThrowIfCancellationRequested();
        if (refused || (sawProviderUpdate && finishReason != OpenAI.Chat.ChatFinishReason.Stop))
            throw new InvalidOperationException("Stream ended without complete output.");
        try { _logger.LogInformation("Stream {ConversationId} requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs} usage {UsageSource} tokens {TotalTokens} prompt {PromptTokens} completion {CompletionTokens}",
            conversationId, settings.RequestedModel, providerModel, settings.ReasoningEffort, watch.ElapsedMilliseconds,
            providerUsage == null ? "Unavailable" : "Provider", providerUsage?.TotalTokenCount, providerUsage?.InputTokenCount, providerUsage?.OutputTokenCount); } catch { }

        operationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(fullResponse.ToString())) throw new InvalidOperationException("Empty stream output.");
        return fullResponse.ToString();
    }

    public override async Task OnConnectedAsync()
    {
        var connectionId = Context.ConnectionId;
        _logger.LogInformation("New client connected: {ConnectionId}", connectionId);

        var session = Context.GetHttpContext()?.Features.Get<Microsoft.AspNetCore.Http.Features.ISessionFeature>()?.Session;
        if (session != null)
        {
            await session.LoadAsync(Context.ConnectionAborted);
            await Groups.AddToGroupAsync(connectionId, SessionGroupName(session.Id), Context.ConnectionAborted);
        }

        // Inform the client they're connected
        await Clients.Client(connectionId).SendAsync("ReceiveMessage",
            "System",
            "<p><i class='text-success'>? Connected to chat server successfully!</i></p>",
            connectionId,
            $"conn-{Guid.NewGuid()}",
            false);

        await base.OnConnectedAsync();
    }

    public static string SessionGroupName(string sessionId) => $"session:{sessionId}";

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var connectionId = Context.ConnectionId;
        _logger.LogInformation("Client disconnected: {ConnectionId}, Reason: {Exception}",
            connectionId,
            exception?.Message ?? "No exception");

        // Nothing can reach an anonymous conversation once its connection has gone.
        foreach (var item in Context.Items.Where(item => ReferenceEquals(item.Value, AnonymousHistory)))
            ChatHistoryCache.TryRemove((string)item.Key, out _);

        await base.OnDisconnectedAsync(exception);
    }

    // Add a test method that can be called directly via SignalR
    public async Task SendTestMessage(string testMessage = "Test from SignalR hub")
    {
        _logger.LogInformation("SignalR test message requested ({CharacterCount} characters)", testMessage.Length);
        
        // Create a comprehensive markdown test message
        var markdownTestContent = $@"**Hub Test Message**: {testMessage}

## Current Time
*{DateTime.Now:yyyy-MM-dd HH:mm:ss}*

### Features Tested:
1. **Bold text** formatting
2. *Italic text* formatting
3. `Inline code` formatting
4. Multiple paragraphs with proper spacing

Here's a code block:
```csharp
public async Task TestMethod() {{
    await Console.WriteLine(""Hello World"");
}}
```

### List Items:
- First item
- Second item with **bold**
- Third item with *italic*
- Fourth item with `code`

> This is a blockquote to test styling

**Connection ID**: `{Context.ConnectionId}`

---

This message demonstrates proper **markdown rendering** with line breaks, formatting, and various elements that should be displayed correctly in the chat interface.";

        await Clients.Caller.SendAsync("ReceiveMessage", 
            "TestBot", 
            markdownTestContent, 
            Context.ConnectionId, 
            $"test-hub-{Guid.NewGuid()}", 
            false);
    }

    // CSV logging functionality
    private static string Sanitize(string value) => value.Replace('\r', ' ').Replace('\n', ' ').Trim();
}

using PromptSpark.Domain.Models.OpenAI;
using Markdig;
using Microsoft.AspNetCore.SignalR;
using Microsoft.SemanticKernel.ChatCompletion;
using Newtonsoft.Json;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Service;
using System.Globalization;

namespace WebSpark.Portal.Areas.PromptSpark.Controllers;

[Area("PromptSpark")]
[Route("PromptSpark/ChatCompletion")]
public class ChatCompletionController(
    IHttpContextAccessor _httpContextAccessor,
    IHubContext<ChatHub> hubContext,
    IModelChatClientFactory modelClients,
    IModelProfileResolver modelResolver,
    IGPTDefinitionService definitionService,
    ILogger<ChatCompletionController> logger,
    IConversationLogService conversationLogService) : PromptSparkBaseController
{

    private async Task EnqueueLog(string conversationId, string sender, string message, string definitionName)
    {
        await conversationLogService.EnqueueAsync(new ConversationLogEntry(conversationId, sender, Sanitize(message), definitionName, DateTime.UtcNow));
    }
    private static string Sanitize(string v) => v.Replace('\r', ' ').Replace('\n', ' ').Trim();


    [HttpGet("{id}/{slug}")]
    public async Task<IActionResult> Variant(int id = 0, string? slug = null)
    {
        logger.LogInformation("Entering Variant method with id: {Id}, slug: {Slug}", id, slug);
        
        try
        {
            if (id == 0)
            {
                logger.LogInformation("ID is 0, redirecting to definition picker");
                // Index list of definitions
                var definitions = await definitionService.GetDefinitionsAsync();
                logger.LogInformation("Retrieved {Count} definitions.", definitions.Count);

                ViewData["Title"] = "Choose Chat Variant - PromptSpark";
                ViewData["Description"] = "Select a GPT chat variant to start your AI-powered conversation with customized prompts and behaviors.";
                ViewData["Keywords"] = "chat variants,gpt variants,prompt definitions,ai models,chat selection";

                // Return to pick definition view
                return View("PickDefinition", definitions);
            }
            
            logger.LogInformation("Attempting to fetch definition with ID: {Id}", id);
            var definitionDto = await definitionService.GetDefinitionDtoAsync(id);

            if (definitionDto == null || definitionDto.DefinitionId == 0)
            {
                logger.LogWarning("Definition Not Found for ID: {Id}. Redirecting to Index.", id);
                TempData["ErrorMessage"] = $"Chat variant with ID {id} was not found.";
                return RedirectToAction("Index");
            }

            logger.LogInformation("Found definition: {Name} (ID: {Id}, Slug: {Slug})", 
                definitionDto.Name, definitionDto.DefinitionId, definitionDto.Slug);

            var session = _httpContextAccessor.HttpContext?.Session;
            if (session is null)
            {
                throw new InvalidOperationException("Session not available");
            }
            session.SetString("DefinitionDto", JsonConvert.SerializeObject(definitionDto));
            logger.LogInformation("Definition stored in session for id: {Id}", id);
            
            if (!string.Equals(definitionDto.Slug, slug, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogInformation("Slug mismatch. Expected: {ExpectedSlug}, Got: {ActualSlug}. Redirecting with correct slug.", 
                    definitionDto.Slug, slug);
                return RedirectToActionPermanent(nameof(Variant), new { id, slug = definitionDto.Slug });
            }
            
            // Set SEO metadata for the variant page
            ViewData["Title"] = $"{definitionDto.Name} - AI Chat";
            ViewData["Description"] = definitionDto.Description ?? $"Interactive AI chat with {definitionDto.Name} variant powered by {definitionDto.Model ?? "GPT"}.";
            ViewData["Keywords"] = $"{definitionDto.Name},ai chat,{definitionDto.Model ?? "gpt"},chat completion,streaming response";
            ViewData["AllowedCanonicalParams"] = new[] { "conversationId" };
            
            logger.LogInformation("Successfully loading variant view for definition: {Name}", definitionDto.Name);
            return View(definitionDto);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in Variant method with ID: {Id}, Slug: {Slug}", id, slug);
            TempData["ErrorMessage"] = "An error occurred while loading the chat variant.";
            return RedirectToAction("Index");
        }
    }



    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        int id = 0;
        logger.LogInformation("Entering Index method with id: {Id}", id);
        try
        {
            if (id == 0)
            {
                // Index list of definitions
                var definitions = await definitionService.GetDefinitionsAsync();
                logger.LogInformation("Retrieved {Count} definitions.", definitions.Count);

                // Return to pick definition view
                return View("PickDefinition", definitions);
            }

            var definitionDto = await definitionService.GetDefinitionDtoAsync(id);
            if (definitionDto == null)
            {
                logger.LogWarning("No definition found for id: {Id}", id);
                return NotFound("Definition not found");
            }

            var session = _httpContextAccessor.HttpContext?.Session;
            if (session is null)
            {
                throw new InvalidOperationException("Session not available");
            }
            session.SetString("DefinitionDto", JsonConvert.SerializeObject(definitionDto));
            logger.LogInformation("Definition stored in session for id: {Id}", id);

            return View(definitionDto);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while processing Index with id: {Id}", id);
            return View("Error"); // Return a user-friendly error view
        }
    }

    [HttpPost]
    [Route("SendMessage")]
    public async Task<IActionResult> SendMessage([FromForm] string message, [FromForm] string? conversationHistory)
    {
        logger.LogInformation("Processing chat request with history length {Length}", conversationHistory?.Length ?? 0);

        if (string.IsNullOrEmpty(message))
        {
            logger.LogWarning("Received empty message.");
            return BadRequest("Message cannot be empty");
        }

        var session = _httpContextAccessor.HttpContext?.Session;
        if (session is null)
        {
            throw new InvalidOperationException("Session not available");
        }
        var definitionDtoJson = session.GetString("DefinitionDto");

        if (string.IsNullOrEmpty(definitionDtoJson))
        {
            logger.LogWarning("DefinitionDto not found in session.");
            return BadRequest("Session expired or invalid");
        }

        var definitionDto = JsonConvert.DeserializeObject<DefinitionDto>(definitionDtoJson);
        if (definitionDto == null)
        {
            logger.LogError("Failed to deserialize DefinitionDto from session.");
            return BadRequest("Invalid session data");
        }

        definitionDto = await definitionService.GetDefinitionDtoAsync(definitionDto.DefinitionId);
        ResolvedModelSettings settings;
        try { settings = modelResolver.Resolve(ModelProfiles.PromptSparkChat, definitionDto); }
        catch (ArgumentException) { return StatusCode(503, "Model configuration is invalid."); }
        using var deadline = ResolvedModelSettings.CreateDeadline(HttpContext.RequestAborted);
        var operationToken = deadline.Token;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        string? providerModel = null;
        OpenAI.Chat.ChatTokenUsage? providerUsage = null;
        OpenAI.Chat.ChatFinishReason? finishReason = null;
        var sawProviderUpdate = false;
        var refused = false;
        logger.LogInformation("Processing message for definition: {Name}", definitionDto.Name);

        // Generate or retrieve a unique conversation identifier
        string? conversationId = session.GetString("ConversationId");
        if (string.IsNullOrEmpty(conversationId) || (conversationHistory?.Length ?? 0) <= 1)
        {
            conversationId = Guid.NewGuid().ToString(); // Generate a new unique identifier for new conversations
            session.SetString("ConversationId", conversationId);
            logger.LogInformation("Generated new conversation ID: {ConversationId}", conversationId);
        }

        var chatHistory = new ChatHistory();
        chatHistory.AddSystemMessage(definitionDto.Prompt);
        chatHistory.AddSystemMessage("You are in a conversation, keep your answers brief, always ask follow-up questions.");

        // Parse the conversationHistory JSON string into a list of messages
        List<string> messages;
        try
        {
            messages = JsonConvert.DeserializeObject<List<string>>(conversationHistory ?? "[]") ?? new List<string>();
            logger.LogInformation("Parsed conversation history with {Count} messages.", messages.Count);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Failed to parse conversation history JSON.");
            return BadRequest("Invalid conversation history format");
        }

        // Populate ChatHistory with messages from conversationHistory
        for (int i = 0; i < messages.Count; i++)
        {
            if (i % 2 == 0)
            {
                chatHistory.AddUserMessage(messages[i]); // Even index - User
                await EnqueueLog(conversationId, "User", messages[i], definitionDto.Name);
            }
            else
            {
                chatHistory.AddSystemMessage(messages[i]); // Odd index - System
                await EnqueueLog(conversationId, "System", messages[i], definitionDto.Name);
            }
        }
        try
        {
            // Add all current connections to the conversation group to ensure they receive messages
            // Since we don't have access to individual connection IDs from the controller,
            // we'll send to all clients instead of using groups for now
            
            var buffer = new StringBuilder();
            var rawMarkdownBuffer = new StringBuilder();
            var messageId = Guid.NewGuid().ToString();
            var isFirstChunk = true;
            var fullHtmlContent = new StringBuilder();

            chatHistory.AddUserMessage(message);
            await foreach (var response in modelClients.GetChatClient(settings).GetStreamingChatMessageContentsAsync(chatHistory,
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
                    buffer.Append(response.Content);
                    rawMarkdownBuffer.Append(response.Content);

                    if (response.Content.Contains('\n') || buffer.Length > 100) // Send on newline or if buffer gets large
                    {
                        var contentToSend = buffer.ToString();
                        fullHtmlContent.Append(contentToSend);                        // Convert full content to HTML each time to ensure complete message is shown
                        var htmlContent = Markdown.ToHtml(fullHtmlContent.ToString());

                        // Send to all clients since we can't reliably manage groups from the controller
                        // In a production environment, consider using a different approach for group management
                        await hubContext.Clients.All.SendAsync("ReceiveMessage", "System", htmlContent, conversationId, messageId, !isFirstChunk, cancellationToken: operationToken);



                        // Log only the first chunk to CSV to avoid duplicates
                        if (isFirstChunk)
                        {
                            await EnqueueLog(conversationId, "System", "Streaming response started...", definitionDto.Name);
                            isFirstChunk = false;
                        }

                        buffer.Clear();
                    }
                }
            }

            // If there's any remaining content in the buffer, send it
            if (buffer.Length > 0)
            {
                var remainingContent = buffer.ToString();
                fullHtmlContent.Append(remainingContent);                // Convert full content to HTML
                var htmlContent = Markdown.ToHtml(fullHtmlContent.ToString());

                // Send final chunk to all clients
                await hubContext.Clients.All.SendAsync("ReceiveMessage", "System", htmlContent, conversationId, messageId, !isFirstChunk, cancellationToken: operationToken);


            }

            operationToken.ThrowIfCancellationRequested();
            if (refused || string.IsNullOrWhiteSpace(rawMarkdownBuffer.ToString()) || (sawProviderUpdate && finishReason != OpenAI.Chat.ChatFinishReason.Stop))
                throw new InvalidOperationException("Stream ended without complete output.");
            try { logger.LogInformation("Stream {ConversationId} requested {RequestedModel} provider {ProviderModel} effort {ReasoningEffort} duration {ElapsedMs} usage {UsageSource} tokens {TotalTokens} prompt {PromptTokens} completion {CompletionTokens}",
                conversationId, settings.RequestedModel, providerModel, settings.ReasoningEffort, watch.ElapsedMilliseconds,
                providerUsage == null ? "Unavailable" : "Provider", providerUsage?.TotalTokenCount, providerUsage?.InputTokenCount, providerUsage?.OutputTokenCount); } catch { }
            // Now that streaming is complete, log the full response to CSV
            operationToken.ThrowIfCancellationRequested();
            var fullResponse = rawMarkdownBuffer.ToString();
            if (!string.IsNullOrEmpty(fullResponse))
            {
                await EnqueueLog(conversationId, "System", fullResponse, definitionDto.Name);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while processing the chat completion request.");
            return StatusCode(500, "An error occurred while processing your request.");
        }

        operationToken.ThrowIfCancellationRequested();
        logger.LogInformation("SendMessage completed successfully.");
        return Ok();
    }
    [HttpPost]
    [Route("ResetConversation")]
    public IActionResult ResetConversation()
    {
        logger.LogInformation("Resetting conversation in session");
        try
        {
            // Clear the conversation ID from session
            _httpContextAccessor.HttpContext?.Session.Remove("ConversationId");
            return Ok(new { success = true, message = "Conversation reset successfully" });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error occurred while resetting conversation");
            return StatusCode(500, "An error occurred while resetting the conversation");
        }
    }    // Define the class to represent a log entry
    public class LogEntry
    {
        public required string ConversationId { get; set; }
        public required string DefinitionName { get; set; }
        public required string Message { get; set; }
        public required string Sender { get; set; }
        public required string Timestamp { get; set; }
    }
}

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace PromptSpark.Domain.PromptSparkChat;

public class PromptSparkHub : Hub
{
    private const string STR_ChatBotName = "PromptSpark";
    private readonly IHubContext<PromptSparkHub> _hubContext;
    private readonly ConversationService _conversationService;
    private readonly ILogger<PromptSparkHub> _logger;

    public PromptSparkHub(
        IHubContext<PromptSparkHub> hubContext,
        ConversationService conversationService,
        ILogger<PromptSparkHub> logger)
    {
        _logger = logger;
        _hubContext = hubContext;
        _conversationService = conversationService;
    }

    public async Task SendMessage(string conversationId, string message)
    {
        // An empty message asks for the current step, which is how a conversation starts.
        if (message is null || message.Length > 8000) throw new HubException("Supply a message up to 8,000 characters.");
        var ownedId = ConversationOwnership.Scope(Context.UserIdentifier, conversationId);
        CancellationToken ct = Context.ConnectionAborted;
        var conversation = _conversationService.Lookup(ownedId);
        try
        {
            var sendArgument = await _conversationService.ProcessUserResponse(conversationId, message, conversation, Clients.Caller, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during workflow progression for conversation {ConversationId}", conversationId);
            await Clients.Caller.SendAsync(MessageType.ReceiveMessage.ToString(), STR_ChatBotName, "An error occurred while processing your request.");
            _conversationService.HandleWorkflowError(ex, conversation);
        }
    }

    public Task SetUserName(string conversationId, string userName, string workflowName)
    {
        if (userName.Length > 100) throw new HubException("Use a display name up to 100 characters.");
        var ownedId = ConversationOwnership.Scope(Context.UserIdentifier, conversationId);
        var conversation = _conversationService.Lookup(ownedId);
        conversation.UserName = userName;
        conversation.Workflow = _conversationService.LoadWorkflow(workflowName);
        if (conversation.CurrentNodeId != conversation.Workflow.StartNode)
        {
            conversation.CurrentNodeId = conversation.Workflow.StartNode;
        }
        _conversationService.Save(ownedId, conversation);
        return Task.CompletedTask;
    }
}

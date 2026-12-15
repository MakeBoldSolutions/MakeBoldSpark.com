using Microsoft.AspNetCore.SignalR;
using System.Security.Cryptography;
using System.Text;

namespace PromptSpark.Domain.PromptSparkChat;

public static class ConversationOwnership
{
    public static string Scope(string? authenticatedUser, string conversationId)
    {
        if (string.IsNullOrWhiteSpace(authenticatedUser) || string.IsNullOrWhiteSpace(conversationId) || conversationId.Length > 200)
            throw new HubException("An authenticated owner and a conversation ID up to 200 characters are required.");
        return "conversation:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(authenticatedUser + "\n" + conversationId)));
    }
}

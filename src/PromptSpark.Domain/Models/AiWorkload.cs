namespace PromptSpark.Domain.Models;

/// <summary>What a prompt is for. The workload, not the prompt, decides which model profile runs it.</summary>
public enum AiWorkload
{
    /// <summary>A character or persona, where the quality of the conversation is the point.</summary>
    Conversation = 1,
    /// <summary>A guided exchange that works towards an outcome.</summary>
    Interactive = 2,
    /// <summary>A single piece of work, such as generated text, code or JSON.</summary>
    Task = 3
}

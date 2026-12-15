using Microsoft.SemanticKernel.Connectors.OpenAI;
using PromptSpark.Domain.Models.OpenAI;

namespace PromptSpark.Domain.Service;

public static class OpenAIRequestSettingsBuilder
{
    public static OpenAiApiRequest BuildRest(ResolvedModelSettings settings, List<Message> messages, object? responseFormat = null) => new()
    {
        model = settings.RequestedModel, messages = messages,
        reasoning_effort = settings.ReasoningEffort, max_completion_tokens = settings.MaxCompletionTokens,
        temperature = settings.Temperature, top_p = settings.TopP, frequency_penalty = settings.FrequencyPenalty,
        response_format = responseFormat
    };

    public static OpenAIPromptExecutionSettings BuildSemanticKernel(ResolvedModelSettings settings, object? responseFormat = null) => new()
    {
        ModelId = settings.RequestedModel, MaxTokens = settings.MaxCompletionTokens, Store = false,
        ReasoningEffort = settings.ReasoningEffort == null ? null : TypedEffort(settings.ReasoningEffort),
        Temperature = settings.Temperature, TopP = settings.TopP, FrequencyPenalty = settings.FrequencyPenalty,
        ResponseFormat = responseFormat
    };

    private static object TypedEffort(string validatedValue)
    {
#pragma warning disable OPENAI001 // Installed SK string converter rejects none; validated typed adapter proven in wire tests.
        return new OpenAI.Chat.ChatReasoningEffortLevel(validatedValue);
#pragma warning restore OPENAI001
    }
}

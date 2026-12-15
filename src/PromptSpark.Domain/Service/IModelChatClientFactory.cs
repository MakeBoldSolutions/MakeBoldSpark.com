using Microsoft.SemanticKernel.ChatCompletion;
using PromptSpark.Domain.Models.OpenAI;

namespace PromptSpark.Domain.Service;

public interface IModelChatClientFactory
{
    IChatCompletionService GetChatClient(ResolvedModelSettings settings);
}

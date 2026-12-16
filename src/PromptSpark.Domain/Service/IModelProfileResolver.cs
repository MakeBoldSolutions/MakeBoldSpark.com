using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;

namespace PromptSpark.Domain.Service;

public interface IModelProfileResolver
{
    ResolvedModelSettings Resolve(string profile, DefinitionDto? definition = null);
}

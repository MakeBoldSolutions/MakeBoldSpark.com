using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;

namespace PromptSpark.Domain.Service;
public interface IGPTService
{
    Task<UserPromptDto> FindResponseByUserPromptTextAsync(string userPrompt);
    Task<UserPromptDto> FindResponseByUserPromptIdAsync(int id);
    Task<List<UserPromptDto>> GetUserPromptsByDefinitionTypeAsync(string definitionType);
    Task<UserPromptDto> RefreshGPTResponse(UserPromptDto req, CancellationToken ct = default);
    Task<UserPromptDto> RefreshUserPromptResponses(UserPromptDto req, CancellationToken ct = default);
    Task RerunAllPrompts(CancellationToken ct = default);
    Task<GPTDefinitionResponse> UpdateGPTResponse(GPTDefinitionResponse gptResponse, CancellationToken ct = default, bool persist = false);
    Task<GPTDefinitionResponse> UpdateGPTResponseJson<T>(GPTDefinitionResponse gptResponse, CancellationToken ct = default);
}


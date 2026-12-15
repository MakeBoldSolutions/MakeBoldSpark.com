using PromptSpark.Domain.Models.OpenAI;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

public sealed record RecipeChatCompletionResult(
    string Content,
    ResolvedModelSettings EffectiveSettings,
    string? ProviderModel = null,
    Usage? Usage = null,
    string? FinishReason = null,
    long ElapsedMilliseconds = 0)
{
    public string RequestedModel => EffectiveSettings.RequestedModel;
}

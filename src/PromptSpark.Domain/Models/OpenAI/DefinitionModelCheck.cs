using PromptSpark.Domain.Service;

namespace PromptSpark.Domain.Models.OpenAI;

// A local settings check, not a provider-access or response-quality certification.
public sealed record DefinitionModelCheck(bool IsValid, string Profile, string? EffectiveModel,
    string? ReasoningEffort, int? CompletionBudget, string? ProfileModel, string? Error)
{
    public static string ProfileFor(DefinitionDto definition) =>
        definition.DefinitionId == ModelProfiles.RecipeDefinitionId ? ModelProfiles.RecipeGeneration : ModelProfiles.For(definition);

    public static DefinitionModelCheck Evaluate(DefinitionDto definition, IModelProfileResolver resolver)
    {
        var profile = ProfileFor(definition);
        string? profileModel = null;
        try { profileModel = resolver.Resolve(profile).RequestedModel; }
        catch (ArgumentException) { /* A definition override can still provide valid settings. */ }
        try
        {
            var settings = resolver.Resolve(profile, definition);
            if (profile == ModelProfiles.RecipeGeneration && !settings.SupportsStrictSchema)
                return new(false, profile, settings.RequestedModel, settings.ReasoningEffort,
                    settings.MaxCompletionTokens, profileModel, "The recipe model must support strict structured output.");
            return new(true, profile, settings.RequestedModel, settings.ReasoningEffort,
                settings.MaxCompletionTokens, profileModel, null);
        }
        catch (ArgumentException error)
        {
            return new(false, profile, null, null, null, profileModel, error.Message);
        }
    }
}

using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.Extensions.Configuration;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;

namespace PromptSpark.Domain.Service;

public sealed class ModelProfileResolver(IConfiguration configuration) : IModelProfileResolver
{
    private static readonly string[] EveryEffort = ["none", "low", "medium", "high", "xhigh", "max"];

    // Finite inventory, not a discoverable/configurable capability registry. The first effort is the default.
    private static readonly IReadOnlyDictionary<string, (string[] Efforts, int Budget, bool Schema)> Models =
        new Dictionary<string, (string[], int, bool)>(StringComparer.Ordinal)
        {
            ["gpt-6-luna"] = (EveryEffort, 65536, true),
            ["gpt-6.1-terra"] = (EveryEffort, 65536, true)
        };

    public ResolvedModelSettings Resolve(string profile, DefinitionDto? definition = null)
    {
        if (!ModelProfiles.All.Contains(profile)) throw new ArgumentException("Unknown workload profile.", nameof(profile));
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        var omissions = new List<string>();

        string? Configured(string key)
        {
            var path = $"OpenAI:Profiles:{profile}:{key}";
            var value = configuration[path];
            if (value != null) { sources[key] = path; return value; }
            var alias = profile == ModelProfiles.PromptSparkChat && key == "Model" ? "MODEL_ID" :
                profile == ModelProfiles.RecipeChat && key is ("Model" or "Temperature" or "TopP" or "FrequencyPenalty" or "MaxCompletionTokens")
                    ? $"RecipeChat:LLM:{(key == "MaxCompletionTokens" ? "MaxTokens" : key)}" : null;
            if (alias != null && configuration[alias] is { } legacy)
            { sources[key] = alias; return legacy; }
            sources[key] = "BuiltIn";
            return null;
        }

        var model = Configured("Model") ?? "gpt-6-luna";
        if (!string.IsNullOrWhiteSpace(definition?.Model))
        { model = definition.Model; sources["Model"] = "Definition"; }
        if (!Models.TryGetValue(model, out var capability)) throw new ArgumentException("Unsupported model setting.", "Model");

        var effort = Configured("ReasoningEffort") ?? capability.Efforts[0];
        if (definition?.ReasoningEffort != null) { effort = definition.ReasoningEffort; sources["ReasoningEffort"] = "Definition"; }
        if (!capability.Efforts.Contains(effort, StringComparer.Ordinal))
            throw new ArgumentException("Unsupported reasoning effort for selected model.", "ReasoningEffort");

        var budgetText = Configured("MaxCompletionTokens");
        var budget = profile == ModelProfiles.RecipeChat ? 1024 : profile == ModelProfiles.RecipeGeneration ? 8192 : 4096;
        if (budgetText != null && !int.TryParse(budgetText, NumberStyles.None, CultureInfo.InvariantCulture, out budget))
            throw new ArgumentException("Invalid completion budget.", "MaxCompletionTokens");
        if (budget <= 0 || budget > capability.Budget) throw new ArgumentException("Completion budget out of range.", "MaxCompletionTokens");

        var temperatureText = Configured("Temperature");
        if (!string.IsNullOrWhiteSpace(definition?.Temperature))
        { temperatureText = definition.Temperature; sources["Temperature"] = "Definition"; }
        var temperature = Parse(temperatureText, "Temperature", 0.7, 0, 2);
        var topP = Parse(Configured("TopP"), "TopP", 0.9, double.Epsilon, 1);
        var penalty = Parse(Configured("FrequencyPenalty"), "FrequencyPenalty", null, -2, 2);
        var supportsSampling = effort == "none";
        if (!supportsSampling)
        { if (temperature != null) omissions.Add("Temperature"); if (topP != null) omissions.Add("TopP"); temperature = null; topP = null; }
        if (penalty != null) { omissions.Add("FrequencyPenalty"); penalty = null; }

        return new ResolvedModelSettings(profile, model, effort, budget, temperature, topP, penalty, capability.Schema,
            new ReadOnlyDictionary<string, string>(sources), omissions.AsReadOnly());
    }

    private static double? Parse(string? text, string name, double? fallback, double minimum, double maximum)
    {
        if (text == null || string.IsNullOrWhiteSpace(text) && name == "Temperature") return fallback;
        if (!double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
            CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value) || value < minimum || value > maximum)
            throw new ArgumentException("Invalid numeric model setting.", name);
        return value;
    }
}

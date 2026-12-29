using System.Globalization;
using Microsoft.Extensions.Configuration;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ModelProfileResolverTests
{
    internal static ModelProfileResolver Resolver(params (string Key, string Value)[] entries) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(entries.ToDictionary(x => x.Key, x => (string?)x.Value)).Build());

    [TestMethod]
    public void BuiltIns_AreIndependent()
    {
        var resolver = Resolver();
        resolver.Resolve(ModelProfiles.PromptSparkChat).RequestedModel.Should().Be("gpt-6-luna");
        resolver.Resolve(ModelProfiles.RecipeChat).MaxCompletionTokens.Should().Be(1024);
        resolver.Resolve(ModelProfiles.RecipeGeneration).RequestedModel.Should().Be("gpt-6-luna");
        resolver.Resolve(ModelProfiles.RecipeChat).RequestedModel.Should().Be("gpt-6-luna");
        resolver.Resolve(ModelProfiles.RecipeGeneration).ReasoningEffort.Should().Be("none");
        resolver.Resolve(ModelProfiles.PromptSparkChat).ReasoningEffort.Should().Be("none");
    }

    [TestMethod]
    public void DefinitionThenProfileThenAliases_ResolvePerField()
    {
        var resolver = Resolver(("MODEL_ID", "gpt-4o"),
            ("OpenAI:Profiles:PromptSparkChat:Model", "gpt-6-luna"),
            ("OpenAI:Profiles:PromptSparkChat:MaxCompletionTokens", "3072"));
        var settings = resolver.Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { Model = "", ReasoningEffort = "low", Temperature = "0" });
        settings.RequestedModel.Should().Be("gpt-6-luna");
        settings.ReasoningEffort.Should().Be("low");
        settings.MaxCompletionTokens.Should().Be(3072);
        settings.Temperature.Should().BeNull();
        settings.Omissions.Should().Contain("Temperature");
        resolver.Resolve(ModelProfiles.PromptSparkChat).RequestedModel.Should().Be("gpt-6-luna");
        // A supported definition model wins over an unsupported profile model.
        Resolver(("OpenAI:Profiles:PromptSparkChat:Model", "gpt-4o"))
            .Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { Model = "gpt-6-luna" }).RequestedModel.Should().Be("gpt-6-luna");
        resolver.Resolve(ModelProfiles.RecipeGeneration).RequestedModel.Should().Be("gpt-6-luna");
    }

    [TestMethod]
    [DataRow("gpt-6.1-sol")]
    [DataRow("gpt-4o")]
    [DataRow("gpt-4o-mini")]
    [DataRow("gpt-4.5-preview")]
    [DataRow("gpt-3.5-turbo")]
    public void RetiredModels_AreRejectedFromEverySource(string model)
    {
        foreach (var profile in ModelProfiles.All)
        {
            Action fromDefinition = () => Resolver().Resolve(profile, new DefinitionDto { Model = model });
            Action fromProfile = () => Resolver(($"OpenAI:Profiles:{profile}:Model", model)).Resolve(profile);
            fromDefinition.Should().Throw<ArgumentException>();
            fromProfile.Should().Throw<ArgumentException>();
        }
        Action fromAlias = () => Resolver(("MODEL_ID", model)).Resolve(ModelProfiles.PromptSparkChat);
        fromAlias.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    [DataRow(null, ModelProfiles.PromptSparkChat, "gpt-6-luna")]
    [DataRow(AiWorkload.Conversation, ModelProfiles.Conversation, "gpt-6-luna")]
    [DataRow(AiWorkload.Interactive, ModelProfiles.Interactive, "gpt-6-luna")]
    [DataRow(AiWorkload.Task, ModelProfiles.Task, "gpt-6-luna")]
    public void ShippedSettings_ChooseTheModelFromTheWorkload(AiWorkload? workload, string profile, string model)
    {
        var resolver = new ModelProfileResolver(new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "backend-settings.json")).Build());
        var definition = new DefinitionDto { Workload = workload };
        ModelProfiles.For(definition).Should().Be(profile);
        resolver.Resolve(ModelProfiles.For(definition), definition).RequestedModel.Should().Be(model);
        definition.Model = "gpt-6.1-terra";
        resolver.Resolve(ModelProfiles.For(definition), definition).RequestedModel.Should().Be("gpt-6.1-terra", "an explicit pin still wins");
    }

    [TestMethod]
    public void DefinitionReasoning_OverridesProfileAndIsValidated()
    {
        var resolver = Resolver(("OpenAI:Profiles:PromptSparkChat:ReasoningEffort", "none"));
        Action resolve = () => resolver.Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { ReasoningEffort = "minimal" });
        resolve.Should().Throw<ArgumentException>();
        resolver.Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { ReasoningEffort = "high" })
            .ReasoningEffort.Should().Be("high");
    }

    [TestMethod]
    public void LegacyRecipeAliases_PreserveValuesAndLoseToNewKeys()
    {
        var resolver = Resolver(("RecipeChat:LLM:MaxTokens", "200"), ("RecipeChat:LLM:Temperature", "0.4"),
            ("OpenAI:Profiles:RecipeChat:Temperature", "0.8"));
        var settings = resolver.Resolve(ModelProfiles.RecipeChat);
        settings.Temperature.Should().Be(0.8);
        settings.MaxCompletionTokens.Should().Be(200);
        Resolver(("RecipeChat:LLM:Model", "gpt-6-luna")).Resolve(ModelProfiles.RecipeChat).RequestedModel.Should().Be("gpt-6-luna");
        Action retiredAlias = () => Resolver(("RecipeChat:LLM:Model", "gpt-4o-mini")).Resolve(ModelProfiles.RecipeChat);
        retiredAlias.Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void Temperature_IsInvariantAndZeroIsExplicit()
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var resolver = Resolver();
            resolver.Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { Model = "", Temperature = "0.25" }).Temperature.Should().Be(0.25);
            resolver.Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { Model = "", Temperature = "0" }).Temperature.Should().Be(0);
            Action comma = () => resolver.Resolve(ModelProfiles.PromptSparkChat, new DefinitionDto { Model = "", Temperature = "0,25" });
            comma.Should().Throw<ArgumentException>();
        }
        finally { CultureInfo.CurrentCulture = old; }
    }

    [TestMethod]
    [DataRow("Model", "unknown-model")]
    [DataRow("ReasoningEffort", "minimal")]
    [DataRow("Temperature", "NaN")]
    [DataRow("Temperature", "2.1")]
    [DataRow("TopP", "0")]
    [DataRow("MaxCompletionTokens", "0")]
    [DataRow("FrequencyPenalty", "3")]
    public void InvalidValues_FailLocally(string key, string value)
    {
        Action resolve = () => Resolver(($"OpenAI:Profiles:PromptSparkChat:{key}", value)).Resolve(ModelProfiles.PromptSparkChat);
        resolve.Should().Throw<ArgumentException>();
    }
}

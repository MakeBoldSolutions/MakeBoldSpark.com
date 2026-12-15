using Microsoft.Extensions.Configuration;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;
using WebSpark.Portal.Areas.PromptSpark.Controllers;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class DefinitionModelCheckTests
{
    [TestMethod]
    [DataRow("gpt-6.1-sol")]
    [DataRow("gpt-3.5-turbo")]
    [DataRow("gpt-4o")]
    [DataRow("gpt-4o-mini")]
    public void ActualSettings_FlagRetiredPinsAndReserveTerraForConversation(string model)
    {
        var resolver = DevelopmentResolver();
        var check = DefinitionModelCheck.Evaluate(new DefinitionDto
        { DefinitionId = 2, Model = model, Temperature = "0.7" }, resolver);
        check.IsValid.Should().BeFalse();
        check.Error.Should().Contain("Unsupported model");
        check.ProfileModel.Should().Be("gpt-6-luna");
        foreach (var profile in ModelProfiles.All)
        {
            resolver.Resolve(profile).RequestedModel.Should().Be(profile == ModelProfiles.Conversation ? "gpt-6.1-terra" : "gpt-6-luna");
            resolver.Resolve(profile).ReasoningEffort.Should().Be("none");
        }
    }

    [TestMethod]
    public void UnknownModel_ReportsSpecificErrorWithoutChangingDefinition()
    {
        var definition = new DefinitionDto { DefinitionId = 26, Model = "gpt-4.5-preview", Temperature = "0.7" };
        var check = DefinitionModelCheck.Evaluate(definition, DevelopmentResolver());
        check.IsValid.Should().BeFalse();
        check.Error.Should().Contain("Unsupported model");
        check.ProfileModel.Should().Be("gpt-6-luna");
        definition.Model.Should().Be("gpt-4.5-preview");
        definition.Temperature.Should().Be("0.7");
    }

    [TestMethod]
    public void UnsupportedReasoning_RemainsAnError()
    {
        var check = DefinitionModelCheck.Evaluate(new DefinitionDto
        { DefinitionId = 2, Model = "gpt-6-luna", ReasoningEffort = "minimal" }, DevelopmentResolver());
        check.IsValid.Should().BeFalse();
        check.Error.Should().Contain("Unsupported reasoning effort");
    }

    [TestMethod]
    public void RecipeCheck_RequiresStrictSchemaAndUsesRecipeProfile()
    {
        var resolver = new Mock<IModelProfileResolver>();
        resolver.Setup(x => x.Resolve(ModelProfiles.RecipeGeneration, It.IsAny<DefinitionDto>()))
            .Returns(new ResolvedModelSettings(ModelProfiles.RecipeGeneration, "synthetic", null, 4096,
                0.7, 0.9, null, false, new Dictionary<string, string>(), []));
        var check = DefinitionModelCheck.Evaluate(new DefinitionDto { DefinitionId = 8 }, resolver.Object);
        check.IsValid.Should().BeFalse();
        check.Error.Should().Contain("strict structured output");
        check.Profile.Should().Be(ModelProfiles.RecipeGeneration);
    }

    [TestMethod]
    public async Task VariantList_ChecksEveryDefinitionReadOnlyAndKeepsValidRowsWhenAnotherFails()
    {
        var variants = new List<DefinitionDto>
        {
            new() { DefinitionId = 2, Model = "gpt-6-luna", Temperature = "0.7" },
            new() { DefinitionId = 26, Model = "gpt-4.5-preview", Temperature = "0.7" },
            new() { DefinitionId = 8, Model = "", Temperature = "" }
        };
        var service = new Mock<IGPTDefinitionService>();
        service.Setup(x => x.GetDefinitionsAsync()).ReturnsAsync(variants);
        var controller = new DefinitionsController(service.Object, DevelopmentResolver());
        await controller.Index();
        var checks = (IReadOnlyDictionary<int, DefinitionModelCheck>)controller.ViewData["ModelChecks"]!;
        checks.Should().HaveCount(3);
        checks[2].IsValid.Should().BeTrue();
        checks[26].IsValid.Should().BeFalse();
        checks[8].EffectiveModel.Should().Be("gpt-6-luna");
        service.Verify(x => x.GetDefinitionsAsync(), Times.Once);
        service.VerifyNoOtherCalls();
        variants[2].Model.Should().BeEmpty();
    }

    private static ModelProfileResolver DevelopmentResolver() => new(new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "backend-settings.json")).Build());
}

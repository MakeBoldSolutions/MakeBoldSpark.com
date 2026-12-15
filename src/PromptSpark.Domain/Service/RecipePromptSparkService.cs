using Microsoft.Extensions.Logging;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;
using MakeBoldSpark.Recipe.Models;

namespace PromptSpark.Domain.Service;

public class RecipePromptSparkService(
    IGPTDefinitionService definitions, MomRecipeRequestService requests, IModelProfileResolver resolver,
    ILogger<RecipePromptSparkService> logger) : IRecipeGPTService
{
    public async Task<RecipeModel> CreateMomGPTRecipe(RecipeModel model, string prompt, string category,
        CancellationToken caller = default, Func<RecipeModel, CancellationToken, Task<RecipeModel>>? persist = null)
    {
        using var deadline = ResolvedModelSettings.CreateDeadline(caller);
        var ct = deadline.Token;
        ct.ThrowIfCancellationRequested();
        var definition = await definitions.GetDefinitionDtoAsync(8);
        ct.ThrowIfCancellationRequested();
        if (definition.DefinitionId != 8) throw new InvalidOperationException("Recipe definition 8 is unavailable.");
        var settings = resolver.Resolve(ModelProfiles.RecipeGeneration, definition);
        var generated = await requests.GenerateAsync(prompt, definition.Prompt, settings, ct);
        ct.ThrowIfCancellationRequested();
        var original = new RecipeModel();
        Copy(model, original);
        var originalId = model.Id;
        var originalDomain = model.DomainID;
        var originalCategoryId = model.RecipeCategoryID;
        var originalCategory = model.RecipeCategory;
        try
        {
            Copy(generated, model);
            model.RecipeCategoryNM = category;
            model.IsApproved = true;
            model.LastViewDT = model.ModifiedDT = DateTime.Now;
            ct.ThrowIfCancellationRequested();
            var result = persist == null ? model : await persist(model, ct);
            ct.ThrowIfCancellationRequested();
            try { logger.LogInformation("Recipe definition {DefinitionId} completed with requested model {Model}", 8, settings.RequestedModel); }
            catch (Exception) { }
            return result;
        }
        catch
        {
            Copy(original, model);
            model.Id = originalId; model.DomainID = originalDomain;
            model.RecipeCategoryID = originalCategoryId; model.RecipeCategory = originalCategory;
            throw;
        }
    }

    public async Task<RecipeModel> GetMomRecipeAIAsync(GPTDefinitionResponse snapshot, CancellationToken caller = default)
    {
        var settings = resolver.Resolve(ModelProfiles.RecipeGeneration, new DefinitionDto
        {
            Model = string.IsNullOrWhiteSpace(snapshot.RequestedModel) ? snapshot.Model : snapshot.RequestedModel,
            Temperature = snapshot.Temperature,
            ReasoningEffort = snapshot.EffectiveReasoningEffort
        });
        using var deadline = ResolvedModelSettings.CreateDeadline(caller);
        return await requests.GenerateAsync(snapshot.UserPrompt ?? "", snapshot.SystemPrompt ?? "", settings, deadline.Token);
    }

    private static void Copy(RecipeModel source, RecipeModel target)
    {
        target.Name = source.Name; target.Description = source.Description; target.Ingredients = source.Ingredients;
        target.Instructions = source.Instructions; target.Servings = source.Servings; target.SEO_Keywords = source.SEO_Keywords;
        target.AuthorNM = source.AuthorNM; target.AverageRating = source.AverageRating; target.RecipeCategoryNM = source.RecipeCategoryNM;
        target.IsApproved = source.IsApproved; target.LastViewDT = source.LastViewDT; target.ModifiedDT = source.ModifiedDT;
    }
}

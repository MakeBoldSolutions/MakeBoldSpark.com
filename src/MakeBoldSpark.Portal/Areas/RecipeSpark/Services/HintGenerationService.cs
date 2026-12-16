using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.Portal.Areas.RecipeSpark.Models;
using MakeBoldSpark.Recipe.Interfaces;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

/// <summary>
/// Service for generating contextual chat hints
/// </summary>
public class HintGenerationService
{
    private readonly RecipeChatContext _context;
    private readonly IRecipeService _recipeService;
    private readonly ILogger<HintGenerationService> _logger;

    public HintGenerationService(
        RecipeChatContext context,
        IRecipeService recipeService,
        ILogger<HintGenerationService> logger)
    {
        _context = context;
        _recipeService = recipeService;
        _logger = logger;
    }

    /// <summary>
    /// Gets hints for a specific recipe
    /// </summary>
    /// <param name="recipeId">The recipe ID</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of applicable hints</returns>
    public async Task<List<ChatHintModel>> GetHintsForRecipeAsync(int recipeId, CancellationToken cancellationToken = default)
    {
        // Get recipe details for context rules evaluation
        var recipe = _recipeService.Get(recipeId);
        
        // Get all active hints (global and recipe-specific)
        var allHints = await _context.ChatHints
            .AsNoTracking()
            .Where(h => h.IsActive && (h.RecipeId == null || h.RecipeId == recipeId))
            .OrderBy(h => h.Priority)
            .ThenBy(h => h.Label)
            .ToListAsync(cancellationToken);

        // Filter hints based on context rules
        var filteredHints = new List<ChatHintModel>();
        
        foreach (var hint in allHints)
        {
            if (await EvaluateContextRulesAsync(hint, recipe))
            {
                filteredHints.Add(new ChatHintModel
                {
                    HintId = hint.HintId,
                    Label = hint.Label,
                    Prompt = hint.Prompt,
                    Category = hint.Category,
                    Priority = hint.Priority,
                    Icon = hint.Icon
                });
            }
        }

        _logger.LogDebug("Retrieved {Count} hints for recipe {RecipeId} after context filtering", filteredHints.Count, recipeId);

        return filteredHints;
    }

    /// <summary>
    /// Evaluates context rules to determine if a hint is applicable
    /// </summary>
    private async Task<bool> EvaluateContextRulesAsync(Data.Entities.ChatHintEntity hint, RecipeModel? recipe)
    {
        // If no context rules, hint is always applicable
        if (string.IsNullOrWhiteSpace(hint.ContextRules))
        {
            return true;
        }

        // If recipe not found, only show global hints without rules
        if (recipe == null)
        {
            return string.IsNullOrWhiteSpace(hint.ContextRules);
        }

        try
        {
            var rules = JsonSerializer.Deserialize<Dictionary<string, object>>(hint.ContextRules);
            if (rules == null) return true;

            // Evaluate requiredIngredients rule
            if (rules.TryGetValue("requiredIngredients", out var requiredIngredientsObj)
                && requiredIngredientsObj is JsonElement requiredIngredientsElement
                && requiredIngredientsElement.ValueKind == JsonValueKind.Array)
            {
                var requiredIngredients = requiredIngredientsElement.EnumerateArray()
                    .Select(e => e.GetString()?.ToLowerInvariant())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();

                var recipeIngredients = recipe.Ingredients?.ToLowerInvariant() ?? "";
                
                if (!requiredIngredients.All(ing => recipeIngredients.Contains(ing ?? "")))
                {
                    return false;
                }
            }

            // Evaluate excludedCategories rule
            if (rules.TryGetValue("excludedCategories", out var excludedCategoriesObj)
                && excludedCategoriesObj is JsonElement excludedCategoriesElement
                && excludedCategoriesElement.ValueKind == JsonValueKind.Array)
            {
                var excludedCategories = excludedCategoriesElement.EnumerateArray()
                    .Select(e => e.GetString()?.ToLowerInvariant())
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();

                var recipeCategory = recipe.RecipeCategoryNM?.ToLowerInvariant() ?? "";
                
                if (excludedCategories.Any(cat => recipeCategory.Contains(cat ?? "")))
                {
                    return false;
                }
            }

            // Evaluate minServings rule
            if (rules.TryGetValue("minServings", out var minServingsObj)
                && minServingsObj is JsonElement minServingsElement
                && minServingsElement.TryGetInt32(out var minServings))
            {
                if (recipe.Servings < minServings)
                {
                    return false;
                }
            }

            // Evaluate maxServings rule
            if (rules.TryGetValue("maxServings", out var maxServingsObj)
                && maxServingsObj is JsonElement maxServingsElement
                && maxServingsElement.TryGetInt32(out var maxServings))
            {
                if (recipe.Servings > maxServings)
                {
                    return false;
                }
            }

            return true;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse context rules for hint {HintId}: {Rules}", hint.HintId, hint.ContextRules);
            return true; // Include hint if rules can't be parsed
        }
    }
}

using MakeBoldSpark.Core.Interfaces;
using MakeBoldSpark.Core.Models;
using MakeBoldSpark.Recipe.Helpers;
using MakeBoldSpark.Recipe.Interfaces;

namespace WebSpark.Portal.Areas.RecipeSpark.Services;

/// <summary>
/// Adapts IRecipeService to IMenuProvider for portal menu integration.
/// Created as part of 006-extract-recipe-library — RecipeProvider no longer implements IMenuProvider.
/// </summary>
public class RecipeMenuAdapter(IRecipeService recipeService) : IMenuProvider
{
    public bool Delete(int Id) => recipeService.Delete(Id);

    public IEnumerable<MenuModel> GetMenuList()
    {
        return recipeService.GetRecipeCategoryList()
            .Select(cat => new MenuModel
            {
                Id = cat.Id,
                Title = cat.Name,
                Controller = "recipe",
                Action = "Category",
                Description = cat.Description,
                Url = RecipeUrlHelper.GetRecipeCategoryURL(cat.Name),
                VirtualPath = RecipeUrlHelper.GetRecipeCategoryURL(cat.Name),
                Icon = "fa fa-food",
                DisplayOrder = cat.DisplayOrder,
                DisplayInNavigation = false
            });
    }

    public MenuModel GetMenuItem(int Id)
    {
        var recipe = recipeService.Get(Id);
        return new MenuModel
        {
            Id = recipe.Id,
            Title = recipe.Name,
            Controller = "recipe",
            Action = "Index",
            Description = recipe.Description,
            Url = recipe.RecipeURL,
            VirtualPath = recipe.RecipeURL,
            Icon = "fa fa-food",
            DisplayOrder = 100,
            DisplayInNavigation = false
        };
    }

    public async Task<MenuModel> GetMenuItemAsync(int Id)
    {
        return await Task.FromResult(GetMenuItem(Id));
    }

    public List<MenuModel> GetSiteMenu(int DomainId)
    {
        var categories = recipeService.GetRecipeCategoryList()
            .Where(c => c.DomainID == DomainId || DomainId == 0)
            .Select(cat => new MenuModel
            {
                Id = cat.Id,
                Title = cat.Name,
                Controller = "recipe",
                Action = "Category",
                Description = cat.Description,
                Url = RecipeUrlHelper.GetRecipeCategoryURL(cat.Name),
                VirtualPath = RecipeUrlHelper.GetRecipeCategoryURL(cat.Name),
                Icon = "fa fa-food",
                DisplayOrder = cat.DisplayOrder,
                DisplayInNavigation = false
            }).ToList();

        var recipes = recipeService.Get()
            .Where(r => r.DomainID == DomainId || DomainId == 0)
            .Select(r => new MenuModel
            {
                Id = r.Id,
                Title = r.Name,
                Controller = "recipe",
                Action = "Index",
                Description = r.Description,
                Url = r.RecipeURL,
                VirtualPath = r.RecipeURL,
                ParentId = r.RecipeCategoryID,
                Icon = "fa fa-food",
                DisplayOrder = 100,
                DisplayInNavigation = false
            }).ToList();

        categories.AddRange(recipes);
        return categories;
    }
}

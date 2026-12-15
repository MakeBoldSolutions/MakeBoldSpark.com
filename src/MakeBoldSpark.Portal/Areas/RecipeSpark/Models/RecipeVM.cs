using System.Text.Json.Serialization;
using MakeBoldSpark.Core.Models.ViewModels;
using MakeBoldSpark.Recipe.Models;

namespace WebSpark.Portal.Areas.RecipeSpark.Models;

/// <summary>
/// Recipe view model for portal presentation layer.
/// Moved from MakeBoldSpark.Core as part of 006-extract-recipe-library.
/// Inherits WebsiteVM (MakeBoldSpark.Core) and uses recipe types from MakeBoldSpark.Recipe.
/// </summary>
public class RecipeVM : WebsiteVM
{
    public RecipeVM()
    {
        Recipe = new();
        Category = new();
        CategoryList = [];
        RecipeList = [];
    }

    public RecipeVM(WebsiteVM website)
    {
        WebsiteId = website.WebsiteId;
        WebsiteName = website.WebsiteName;
        WebsiteStyle = website.WebsiteStyle;
        CurrentStyle = website.CurrentStyle;
        IsRecipeSite = website.IsRecipeSite;
        Template = website.Template;
        SiteUrl = website.SiteUrl;
        MetaDescription = website.MetaDescription;
        MetaKeywords = website.MetaKeywords;
        PageTitle = website.PageTitle;
        Menu = website.Menu;
        StyleList = website.StyleList;
        StyleUrl = website.StyleUrl;
        Recipe = new();
        Category = new();
        CategoryList = [];
        RecipeList = [];
    }

    [JsonPropertyName("category")]
    public RecipeCategoryModel Category { get; set; }

    [JsonPropertyName("category_list")]
    public List<RecipeCategoryModel> CategoryList { get; set; }

    [JsonPropertyName("recipe")]
    public RecipeModel Recipe { get; set; }

    [JsonPropertyName("recipes")]
    public List<RecipeModel> RecipeList { get; set; }
}

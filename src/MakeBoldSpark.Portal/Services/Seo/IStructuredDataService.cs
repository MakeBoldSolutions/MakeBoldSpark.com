namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Service for generating Schema.org JSON-LD structured data
/// </summary>
public interface IStructuredDataService
{
    /// <summary>
    /// Generate Organization schema (home page)
    /// </summary>
    IStructuredDataSchema GetOrganizationSchema();

    /// <summary>
    /// Generate WebSite schema with SearchAction (home page)
    /// </summary>
    IStructuredDataSchema? GetWebSiteSchema();

    /// <summary>
    /// Generate BreadcrumbList schema for a path
    /// </summary>
    IStructuredDataSchema? GetBreadcrumbSchema(string path);

    /// <summary>
    /// Serialize schema to JSON-LD string
    /// </summary>
    string ToJsonLd(IStructuredDataSchema schema);

    /// <summary>
    /// Generate Article schema for blog posts
    /// </summary>
    IStructuredDataSchema? GetArticleSchema(ArticleSchemaData data);

    /// <summary>
    /// Generate Recipe schema for recipe details
    /// </summary>
    IStructuredDataSchema? GetRecipeSchema(RecipeSchemaData data);

    /// <summary>
    /// Generate HowTo schema for instructional content
    /// </summary>
    IStructuredDataSchema? GetHowToSchema(HowToSchemaData data);

    /// <summary>
    /// Generate FAQPage schema for FAQ pages
    /// </summary>
    IStructuredDataSchema? GetFAQPageSchema(List<FAQItem> questions);
}

/// <summary>
/// Data for Article schema
/// </summary>
 public record ArticleSchemaData(
    string Headline,
    string Description,
    string Image,
    DateTime DatePublished,
    DateTime DateModified,
    string AuthorName,
    string Url);

/// <summary>
/// Data for Recipe schema
/// </summary>
public record RecipeSchemaData(
    string Name,
    string Description,
    string Image,
    string AuthorName,
    DateTime DatePublished,
    string PrepTime,
    string CookTime,
    string TotalTime,
    string RecipeYield,
    List<string> Ingredients,
    List<string> Instructions,
    RecipeNutrition? Nutrition);

public record RecipeNutrition(
    string Calories,
    string FatContent,
    string ProteinContent,
    string CarbohydrateContent);

/// <summary>
/// Data for HowTo schema
/// </summary>
public record HowToSchemaData(
    string Name,
    string Description,
    string Image,
    string TotalTime,
    List<HowToStep> Steps);

public record HowToStep(int Position, string Text);

/// <summary>
/// FAQ item
/// </summary>
public record FAQItem(string Question, string Answer);

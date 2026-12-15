using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Implementation of structured data service with placeholder payloads
/// </summary>
public class StructuredDataService : IStructuredDataService
{
    private readonly SeoOptions _options;
    private readonly INavigationMetadataService _metadataService;
    private readonly ILogger<StructuredDataService> _logger;

    public StructuredDataService(
        IOptions<SeoOptions> options,
        INavigationMetadataService metadataService,
        ILogger<StructuredDataService> logger)
    {
        _options = options.Value;
        _metadataService = metadataService;
        _logger = logger;
    }

    public IStructuredDataSchema GetOrganizationSchema()
    {
        return new OrganizationSchema
        {
            Name = _options.OrganizationName,
            Url = _options.BaseUrl,
            Logo = _options.BaseUrl.TrimEnd('/') + "/" + _options.OrganizationLogo.TrimStart('/'),
            SameAs = _options.SocialProfiles,
            ContactPoint = new ContactPoint
            {
                ContactType = "Technical Support",
                Email = _options.ContactEmail
            }
        };
    }

    public IStructuredDataSchema? GetWebSiteSchema()
    {
        if (!_options.HasSiteSearch)
            return null;

        return new WebSiteSchema
        {
            Name = _options.SiteName,
            Url = _options.BaseUrl,
            PotentialAction = new SearchAction
            {
                Target = _options.BaseUrl.TrimEnd('/') + "/" + _options.SearchUrlTemplate.TrimStart('/'),
                QueryInput = "required name=search_term_string"
            }
        };
    }

    public IStructuredDataSchema? GetBreadcrumbSchema(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path == "/")
            return null;

        var breadcrumbs = BuildBreadcrumbs(path);
        if (breadcrumbs.Count < 2)
            return null;

        return new BreadcrumbListSchema
        {
            ItemListElement = breadcrumbs
        };
    }

    public string ToJsonLd(IStructuredDataSchema schema)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        return JsonSerializer.Serialize(schema.ToJsonLd(), options);
    }

    private List<BreadcrumbItem> BuildBreadcrumbs(string path)
    {
        var breadcrumbs = new List<BreadcrumbItem>
        {
            new BreadcrumbItem
            {
                Position = 1,
                Name = "Home",
                Item = _options.BaseUrl
            }
        };

        if (path == "/")
            return breadcrumbs;

        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var currentPath = "";

        for (int i = 0; i < segments.Length; i++)
        {
            currentPath += "/" + segments[i];
            var metadata = _metadataService.TryMatch(currentPath);
            var name = metadata.title ?? segments[i];

            breadcrumbs.Add(new BreadcrumbItem
            {
                Position = i + 2,
                Name = name,
                Item = _options.BaseUrl.TrimEnd('/') + currentPath
            });
        }

        return breadcrumbs;
    }

    public IStructuredDataSchema? GetArticleSchema(ArticleSchemaData data)
    {
        if (string.IsNullOrWhiteSpace(data.Headline))
            return null;

        return new ArticleSchema
        {
            Headline = data.Headline,
            Description = data.Description,
            Image = EnsureAbsoluteUrl(data.Image),
            DatePublished = data.DatePublished.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            DateModified = data.DateModified.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Author = new Person { Name = data.AuthorName },
            Publisher = new Organization
            {
                Name = _options.OrganizationName,
                Logo = new ImageObject { Url = EnsureAbsoluteUrl(_options.OrganizationLogo) }
            },
            MainEntityOfPage = data.Url
        };
    }

    public IStructuredDataSchema? GetRecipeSchema(RecipeSchemaData data)
    {
        if (string.IsNullOrWhiteSpace(data.Name))
            return null;

        return new RecipeSchema
        {
            Name = data.Name,
            Description = data.Description,
            Image = EnsureAbsoluteUrl(data.Image),
            Author = new Person { Name = data.AuthorName },
            DatePublished = data.DatePublished.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            PrepTime = data.PrepTime,
            CookTime = data.CookTime,
            TotalTime = data.TotalTime,
            RecipeYield = data.RecipeYield,
            RecipeIngredient = data.Ingredients,
            RecipeInstructions = [.. data.Instructions.Select((instruction, index) => new HowToStepSchema
            {
                Position = index + 1,
                Text = instruction
            })],
            Nutrition = data.Nutrition != null ? new NutritionInformation
            {
                Calories = data.Nutrition.Calories,
                FatContent = data.Nutrition.FatContent,
                ProteinContent = data.Nutrition.ProteinContent,
                CarbohydrateContent = data.Nutrition.CarbohydrateContent
            } : null
        };
    }

    public IStructuredDataSchema? GetHowToSchema(HowToSchemaData data)
    {
        if (string.IsNullOrWhiteSpace(data.Name) || data.Steps == null || !data.Steps.Any())
            return null;

        return new HowToSchema
        {
            Name = data.Name,
            Description = data.Description,
            Image = EnsureAbsoluteUrl(data.Image),
            TotalTime = data.TotalTime,
            Step = [.. data.Steps.Select(step => new HowToStepSchema
            {
                Position = step.Position,
                Text = step.Text
            })]
        };
    }

    public IStructuredDataSchema? GetFAQPageSchema(List<FAQItem> questions)
    {
        if (questions == null || !questions.Any())
            return null;

        return new FAQPageSchema
        {
            MainEntity = [.. questions.Select(q => new Question
            {
                Name = q.Question,
                AcceptedAnswer = new Answer { Text = q.Answer }
            })]
        };
    }

    private string EnsureAbsoluteUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        if (url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return url;

        return _options.BaseUrl.TrimEnd('/') + "/" + url.TrimStart('/');
    }
}

// Schema classes

public class OrganizationSchema : IStructuredDataSchema
{
    public string Type => "Organization";
    public string Context => "https://schema.org";
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Logo { get; set; } = string.Empty;
    public List<string> SameAs { get; set; } = [];
    public ContactPoint ContactPoint { get; set; } = new();

    public object ToJsonLd() => new
    {
        context = Context,
        type = Type,
        name = Name,
        url = Url,
        logo = Logo,
        sameAs = SameAs,
        contactPoint = new
        {
            type = "ContactPoint",
            contactType = ContactPoint.ContactType,
            email = ContactPoint.Email
        }
    };
}

public class ContactPoint
{
    public string ContactType { get; set; } = "Technical Support";
    public string Email { get; set; } = string.Empty;
}

public class WebSiteSchema : IStructuredDataSchema
{
    public string Type => "WebSite";
    public string Context => "https://schema.org";
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public SearchAction PotentialAction { get; set; } = new();

    public object ToJsonLd() => new
    {
        context = Context,
        type = Type,
        name = Name,
        url = Url,
        potentialAction = new
        {
            type = "SearchAction",
            target = PotentialAction.Target,
            queryInput = PotentialAction.QueryInput
        }
    };
}

public class SearchAction
{
    public string Target { get; set; } = string.Empty;
    public string QueryInput { get; set; } = "required name=search_term_string";
}

public class BreadcrumbListSchema : IStructuredDataSchema
{
    public string Type => "BreadcrumbList";
    public string Context => "https://schema.org";
    public List<BreadcrumbItem> ItemListElement { get; set; } = [];

    public object ToJsonLd() => new
    {
        context = Context,
        type = Type,
        itemListElement = ItemListElement.Select(item => new
        {
            type = "ListItem",
            position = item.Position,
            name = item.Name,
            item = item.Item
        })
    };
}

public class BreadcrumbItem
{
    public int Position { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Item { get; set; } = string.Empty;
}

public class ArticleSchema : IStructuredDataSchema
{
    public string Type => "Article";
    public string Context => "https://schema.org";
    public string Headline { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public string DatePublished { get; set; } = string.Empty;
    public string DateModified { get; set; } = string.Empty;
    public Person Author { get; set; } = new();
    public Organization Publisher { get; set; } = new();
    public string MainEntityOfPage { get; set; } = string.Empty;

    public object ToJsonLd() => new
    {
        context = "https://schema.org",
        type = Type,
        headline = Headline,
        description = Description,
        image = Image,
        datePublished = DatePublished,
        dateModified = DateModified,
        author = new
        {
            type = "Person",
            name = Author.Name
        },
        publisher = new
        {
            type = "Organization",
            name = Publisher.Name,
            logo = new
            {
                type = "ImageObject",
                url = Publisher.Logo.Url
            }
        },
        mainEntityOfPage = MainEntityOfPage
    };
}

public class RecipeSchema : IStructuredDataSchema
{
    public string Type => "Recipe";
    public string Context => "https://schema.org";
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public Person Author { get; set; } = new();
    public string DatePublished { get; set; } = string.Empty;
    public string PrepTime { get; set; } = string.Empty;
    public string CookTime { get; set; } = string.Empty;
    public string TotalTime { get; set; } = string.Empty;
    public string RecipeYield { get; set; } = string.Empty;
    public List<string> RecipeIngredient { get; set; } = [];
    public List<HowToStepSchema> RecipeInstructions { get; set; } = [];
    public NutritionInformation? Nutrition { get; set; }

    public object ToJsonLd()
    {
        var jsonLd = new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = Type,
            ["name"] = Name,
            ["description"] = Description,
            ["image"] = Image,
            ["author"] = new { type = "Person", name = Author.Name },
            ["datePublished"] = DatePublished,
            ["prepTime"] = PrepTime,
            ["cookTime"] = CookTime,
            ["totalTime"] = TotalTime,
            ["recipeYield"] = RecipeYield,
            ["recipeIngredient"] = RecipeIngredient,
            ["recipeInstructions"] = RecipeInstructions.Select(step => new
            {
                type = "HowToStep",
                position = step.Position,
                text = step.Text
            }).ToArray()
        };

        if (Nutrition != null)
        {
            jsonLd["nutrition"] = new
            {
                type = "NutritionInformation",
                calories = Nutrition.Calories,
                fatContent = Nutrition.FatContent,
                proteinContent = Nutrition.ProteinContent,
                carbohydrateContent = Nutrition.CarbohydrateContent
            };
        }

        return jsonLd;
    }
}

public class HowToSchema : IStructuredDataSchema
{
    public string Type => "HowTo";
    public string Context => "https://schema.org";
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public string TotalTime { get; set; } = string.Empty;
    public List<HowToStepSchema> Step { get; set; } = [];

    public object ToJsonLd() => new
    {
        context = "https://schema.org",
        type = Type,
        name = Name,
        description = Description,
        image = Image,
        totalTime = TotalTime,
        step = Step.Select(s => new
        {
            type = "HowToStep",
            position = s.Position,
            text = s.Text
        }).ToArray()
    };
}

public class FAQPageSchema : IStructuredDataSchema
{
    public string Type => "FAQPage";
    public string Context => "https://schema.org";
    public List<Question> MainEntity { get; set; } = [];

    public object ToJsonLd() => new
    {
        context = "https://schema.org",
        type = Type,
        mainEntity = MainEntity.Select(q => new
        {
            type = "Question",
            name = q.Name,
            acceptedAnswer = new
            {
                type = "Answer",
                text = q.AcceptedAnswer.Text
            }
        }).ToArray()
    };
}

public class Person
{
    public string Name { get; set; } = string.Empty;
}

public class Organization
{
    public string Name { get; set; } = string.Empty;
    public ImageObject Logo { get; set; } = new();
}

public class ImageObject
{
    public string Url { get; set; } = string.Empty;
}

public class HowToStepSchema
{
    public int Position { get; set; }
    public string Text { get; set; } = string.Empty;
}

public class NutritionInformation
{
    public string Calories { get; set; } = string.Empty;
    public string FatContent { get; set; } = string.Empty;
    public string ProteinContent { get; set; } = string.Empty;
    public string CarbohydrateContent { get; set; } = string.Empty;
}

public class Question
{
    public string Name { get; set; } = string.Empty;
    public Answer AcceptedAnswer { get; set; } = new();
}

public class Answer
{
    public string Text { get; set; } = string.Empty;
}

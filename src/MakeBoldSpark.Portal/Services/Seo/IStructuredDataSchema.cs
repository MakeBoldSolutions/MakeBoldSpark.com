namespace WebSpark.Portal.Services.Seo;

/// <summary>
/// Base interface for all Schema.org structured data schemas
/// </summary>
public interface IStructuredDataSchema
{
    string Type { get; }
    string Context => "https://schema.org";
    object ToJsonLd();
}

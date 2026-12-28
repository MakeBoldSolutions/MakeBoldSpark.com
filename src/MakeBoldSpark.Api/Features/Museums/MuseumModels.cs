using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MakeBoldSpark.Api.Features.Museums;

/// <summary>
/// One museum: the stored record, the import format and the detail response. A field exists here only if the contract
/// names it, so a field added to MuseumSpark's data later is neither stored nor returned until it is added here.
/// </summary>
public class Museum
{
    [JsonPropertyName("museum_id")] public required string MuseumId { get; set; }
    [JsonPropertyName("museum_name")] public required string MuseumName { get; set; }
    [JsonPropertyName("country")] public required string Country { get; set; }
    [JsonPropertyName("state_province")] public required string StateProvince { get; set; }
    [JsonPropertyName("city")] public required string City { get; set; }
    [JsonPropertyName("museum_type")] public required string MuseumType { get; set; }
    [JsonPropertyName("primary_domain")] public string? PrimaryDomain { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("website")] public string? Website { get; set; }
    [JsonPropertyName("time_needed")] public string? TimeNeeded { get; set; }
    [JsonPropertyName("is_scored")] public required bool IsScored { get; set; }
    [JsonPropertyName("reputation")] public int? Reputation { get; set; }
    [JsonPropertyName("collection_tier")] public int? CollectionTier { get; set; }
    [JsonPropertyName("priority_score"), Description("Lower is better")] public double? PriorityScore { get; set; }
    [JsonPropertyName("overall_quality_score"), Description("Higher is better")] public double? OverallQualityScore { get; set; }
    [JsonPropertyName("alternate_names")] public List<string>? AlternateNames { get; set; }
    [JsonPropertyName("primary_art")] public string? PrimaryArt { get; set; }
    [JsonPropertyName("impressionist_strength")] public int? ImpressionistStrength { get; set; }
    [JsonPropertyName("modern_contemporary_strength")] public int? ModernContemporaryStrength { get; set; }
    [JsonPropertyName("historical_context_score")] public int? HistoricalContextScore { get; set; }
    [JsonPropertyName("eca_score")] public int? EcaScore { get; set; }
    [JsonPropertyName("collection_based_strength")] public int? CollectionBasedStrength { get; set; }
    [JsonPropertyName("must_see_candidate")] public bool? MustSeeCandidate { get; set; }
    [JsonPropertyName("nearby_museum_count")] public int? NearbyMuseumCount { get; set; }
    [JsonPropertyName("content_summary")] public string? ContentSummary { get; set; }
    [JsonPropertyName("content_description"), Description("Markdown")] public string? ContentDescription { get; set; }
    [JsonPropertyName("content_highlights")] public List<string>? ContentHighlights { get; set; }
    [JsonPropertyName("content_source"), Description("Shows when the text was AI-generated")] public string? ContentSource { get; set; }
    [JsonPropertyName("content_model")] public string? ContentModel { get; set; }
    [JsonPropertyName("tickets_url")] public string? TicketsUrl { get; set; }
    [JsonPropertyName("open_hours_url")] public string? OpenHoursUrl { get; set; }
    [JsonPropertyName("accessibility_url")] public string? AccessibilityUrl { get; set; }
    [JsonPropertyName("place_id"), Description("Google Maps place ID, for linking")] public string? PlaceId { get; set; }
    [JsonPropertyName("updated_at")] public string? UpdatedAt { get; set; }

    /// <summary>Name and city without capitals or accents, for searching. Never leaves the server.</summary>
    [JsonIgnore] public string SearchText { get; set; } = "";
}

public record MuseumSummary(
    [property: JsonPropertyName("museum_id")] string MuseumId,
    [property: JsonPropertyName("museum_name")] string MuseumName,
    [property: JsonPropertyName("country")] string Country,
    [property: JsonPropertyName("state_province")] string StateProvince,
    [property: JsonPropertyName("city")] string City,
    [property: JsonPropertyName("museum_type")] string MuseumType,
    [property: JsonPropertyName("primary_domain")] string? PrimaryDomain,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("website")] string? Website,
    [property: JsonPropertyName("time_needed")] string? TimeNeeded,
    [property: JsonPropertyName("is_scored")] bool IsScored,
    [property: JsonPropertyName("reputation")] int? Reputation,
    [property: JsonPropertyName("collection_tier")] int? CollectionTier,
    [property: JsonPropertyName("priority_score"), Description("Lower is better")] double? PriorityScore,
    [property: JsonPropertyName("overall_quality_score"), Description("Higher is better")] double? OverallQualityScore);

public record MuseumPage(
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("limit")] int Limit,
    [property: JsonPropertyName("offset")] int Offset,
    [property: JsonPropertyName("results")] List<MuseumSummary> Results);

public record MuseumFacet(
    [property: JsonPropertyName("value")] string Value,
    [property: JsonPropertyName("count")] int Count);

public record MuseumFacets(
    [property: JsonPropertyName("country")] List<MuseumFacet> Country,
    [property: JsonPropertyName("state_province")] List<MuseumFacet> StateProvince,
    [property: JsonPropertyName("museum_type")] List<MuseumFacet> MuseumType,
    [property: JsonPropertyName("primary_domain")] List<MuseumFacet> PrimaryDomain);

public record MuseumImportResult(
    [property: JsonPropertyName("source_generated_at")] string SourceGeneratedAt,
    [property: JsonPropertyName("added")] int Added,
    [property: JsonPropertyName("updated")] int Updated,
    [property: JsonPropertyName("unchanged")] int Unchanged,
    [property: JsonPropertyName("removed")] int Removed,
    [property: JsonPropertyName("total")] int Total);

public static class MuseumJson
{
    /// <summary>Leaves out missing values and writes accents as they are. The response is JSON, never part of a page.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

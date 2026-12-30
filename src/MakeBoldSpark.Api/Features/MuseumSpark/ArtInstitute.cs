using System.Net;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Features.Members;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

/// <summary>What the Art Institute of Chicago publishes about one artwork.</summary>
public record Artwork(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("artist_title")] string? Artist,
    [property: JsonPropertyName("artist_display")] string? ArtistDetails,
    [property: JsonPropertyName("date_display")] string? Date,
    [property: JsonPropertyName("place_of_origin")] string? Origin,
    [property: JsonPropertyName("medium_display")] string? Medium,
    [property: JsonPropertyName("dimensions")] string? Dimensions,
    [property: JsonPropertyName("style_title")] string? Style,
    [property: JsonPropertyName("credit_line")] string? Credit,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("thumbnail")] ArtworkPicture? Picture);

public record ArtworkPicture([property: JsonPropertyName("alt_text")] string? Text);

/// <summary>Reads artworks from the museum's public API, so that a browser cannot make up what is saved or asked about.</summary>
public partial class ArtInstitute(HttpClient http)
{
    private const string Fields = "id,title,artist_title,artist_display,date_display,place_of_origin,medium_display,dimensions,style_title,credit_line,description,thumbnail";

    private sealed record Answer([property: JsonPropertyName("data")] Artwork? Data);

    public static void Configure(HttpClient http)
    {
        http.BaseAddress = new("https://api.artic.edu/");
        http.Timeout = TimeSpan.FromSeconds(10);
        http.DefaultRequestHeaders.Add("AIC-User-Agent", "MuseumSpark");
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MuseumSpark/1.0");
    }

    public async Task<Artwork> FindAsync(int id, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync($"api/v1/artworks/{id}?fields={Fields}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound) throw MissingArtwork();
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<Answer>(ct))?.Data ?? throw MissingArtwork();
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new MemberRefusal(StatusCodes.Status503ServiceUnavailable, "The Art Institute cannot be reached right now. Please try again later.");
        }
    }

    private static MemberRefusal MissingArtwork() => new(StatusCodes.Status404NotFound, "The Art Institute does not list this artwork.");

    /// <summary>The museum writes its descriptions in HTML.</summary>
    public static string PlainText(string? html) => WebUtility.HtmlDecode(Tag().Replace(html ?? "", " ")).Trim();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();
}

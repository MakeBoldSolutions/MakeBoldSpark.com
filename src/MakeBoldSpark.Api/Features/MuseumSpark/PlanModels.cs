using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Features.Members;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

public record PlanDay([property: JsonPropertyName("night_town")] string? NightTown);

public record PlanStop(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("museum_id")] string? MuseumId,
    [property: JsonPropertyName("museum_name")] string? MuseumName,
    [property: JsonPropertyName("day")] int Day,
    [property: JsonPropertyName("minutes")] int? Minutes);

public record TripInput(
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("format")] int Format,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("start_date")] DateOnly? StartDate,
    [property: JsonPropertyName("start_town")] string? StartTown,
    [property: JsonPropertyName("days")] List<PlanDay?>? Days,
    [property: JsonPropertyName("note")] string? Note,
    [property: JsonPropertyName("stops")] List<PlanStop?>? Stops,
    [property: JsonPropertyName("done")] List<string?>? Done);

public record PlanTrip(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("format")] int Format,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("start_date")] DateOnly? StartDate,
    [property: JsonPropertyName("start_town")] string StartTown,
    [property: JsonPropertyName("days")] List<PlanDay> Days,
    [property: JsonPropertyName("note")] string Note,
    [property: JsonPropertyName("stops")] List<PlanStop> Stops,
    [property: JsonPropertyName("done")] List<string> Done,
    [property: JsonPropertyName("updated_at")] DateTime UpdatedAt)
{
    /// <summary>Whether saving this would change nothing. A browser that got no answer sends the same again.</summary>
    public bool Holds(TripInput trip) => (Name, StartDate, StartTown, Note) == (trip.Name, trip.StartDate, trip.StartTown, trip.Note)
        && Days.SequenceEqual(trip.Days!) && Stops.SequenceEqual(trip.Stops!) && Done.SequenceEqual(trip.Done!);
}

public record NoteInput(
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("museum_id")] string? MuseumId,
    [property: JsonPropertyName("museum_name")] string? MuseumName,
    [property: JsonPropertyName("kind")] string? Kind,
    [property: JsonPropertyName("text")] string? Text);

public record PlanNote(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("version")] int Version,
    [property: JsonPropertyName("museum_id")] string? MuseumId,
    [property: JsonPropertyName("museum_name")] string? MuseumName,
    [property: JsonPropertyName("kind")] string? Kind,
    [property: JsonPropertyName("text")] string? Text);

public record NoteList([property: JsonPropertyName("notes")] List<PlanNote?>? Notes);

public record CardList([property: JsonPropertyName("cards")] List<string?>? Cards);

public record VisitInput(
    [property: JsonPropertyName("museum_name")] string? MuseumName,
    [property: JsonPropertyName("visited_on")] DateOnly? VisitedOn);

public record PlanVisit(
    [property: JsonPropertyName("museum_id")] string? MuseumId,
    [property: JsonPropertyName("museum_name")] string? MuseumName,
    [property: JsonPropertyName("visited_on")] DateOnly? VisitedOn,
    [property: JsonPropertyName("saved_at")] DateTime? SavedAt);

public record VisitList([property: JsonPropertyName("visits")] List<PlanVisit?>? Visits);

public record Plan(
    [property: JsonPropertyName("trips")] List<PlanTrip> Trips,
    [property: JsonPropertyName("notes")] List<PlanNote> Notes,
    [property: JsonPropertyName("cards")] List<string> Cards,
    [property: JsonPropertyName("visits")] List<PlanVisit> Visits);

/// <summary>What a trip, a note and a visit may hold. The same limits are in the site, in trips.ts, notes.ts and visits.ts.</summary>
internal static partial class PlanRules
{
    public const int Format = 1, MaxTrips = 100, MaxNotes = 2000, MaxVisits = 2000, MaxBatch = 100;
    private const int MaxDays = 30, MaxStops = 100, MaxText = 2000, MaxCards = 20;
    private static readonly DateOnly FirstVisit = new(1900, 1, 1);
    private static readonly string[] Kinds = ["see", "todo", "practical", "nearby", "memory"];

    public static void CheckId(string? id) => Check(id is not null && PlanId().IsMatch(id), "This ID cannot be used.");

    public static void CheckTrip(TripInput trip)
    {
        // A site with another format would lose what it does not know.
        Check(trip.Format == Format, "This trip comes from another version of the site. Reload the page and try again.");
        Check(trip.Version >= 0, "The version is wrong.");
        Check(trip.Name is { Length: <= 100 } && !string.IsNullOrWhiteSpace(trip.Name), "Give the trip a name of at most 100 characters.");
        Check(trip.Note is { Length: <= MaxText }, "The note of a trip can have 2,000 characters.");
        Check(IsTown(trip.StartTown) && trip.Days is { Count: <= MaxDays } && trip.Days.All(day => IsTown(day?.NightTown)), "The days of this trip are wrong.");
        Check(trip.Stops is { Count: <= MaxStops } && trip.Stops.All(stop => stop is { Type: "museum", Minutes: null or (>= 0 and <= 1440) }
            && stop.Day >= 0 && stop.Day <= trip.Days!.Count && IsMuseum(stop.MuseumId, stop.MuseumName)), "The museums of this trip are wrong.");
        Check(trip.Stops!.DistinctBy(stop => stop!.MuseumId).Count() == trip.Stops!.Count, "A museum can be in a trip only once.");
        Check(trip.Done is { Count: <= MaxNotes } && trip.Done.All(id => id is not null && PlanId().IsMatch(id)), "The to-dos of this trip are wrong.");
    }

    public static void CheckNote(string? museumId, string? museumName, string? kind, string? text)
    {
        Check(IsMuseum(museumId, museumName) && Kinds.Contains(kind), "This note is wrong.");
        Check(text is { Length: <= MaxText } && !string.IsNullOrWhiteSpace(text), "A note needs a text of at most 2,000 characters.");
    }

    /// <summary>Until tomorrow in UTC, because it can be tomorrow already where the member is.</summary>
    public static void CheckVisit(string? museumId, string? museumName, DateOnly? visitedOn, DateTime now)
    {
        Check(IsMuseum(museumId, museumName), "This museum cannot be marked as visited.");
        Check(visitedOn is null || visitedOn >= FirstVisit && visitedOn <= DateOnly.FromDateTime(now).AddDays(1), "The date of a visit must be from 1900 until today.");
    }

    public static List<string> CheckCards(CardList input)
    {
        Check(input.Cards is { Count: <= MaxCards } && input.Cards.All(card => card is { Length: > 0 and <= 40 }), "These cards are wrong.");
        return input.Cards!.ConvertAll(card => card!);
    }

    public static void Check(bool right, string message)
    {
        if (!right) throw MemberRefusal.Invalid(message);
    }

    private static bool IsTown(string? town) => town is { Length: <= 100 };
    private static bool IsMuseum(string? id, string? name) => id is not null && MuseumId().IsMatch(id) && name is { Length: > 0 and <= 300 };

    [GeneratedRegex(@"\A[A-Za-z0-9-]{1,100}\z")] private static partial Regex PlanId();
    [GeneratedRegex(@"\A[a-z0-9-]{1,200}\z")] private static partial Regex MuseumId();
}

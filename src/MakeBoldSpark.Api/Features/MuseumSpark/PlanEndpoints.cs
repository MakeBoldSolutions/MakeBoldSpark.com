using System.Security.Claims;
using MakeBoldSpark.Api.Features.Members;
using Microsoft.AspNetCore.Mvc;
using static Microsoft.AspNetCore.Http.StatusCodes;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

/// <summary>Routes for a member's trips, notes and visits.</summary>
internal static class PlanEndpoints
{
    public static void MapPlan(this RouteGroupBuilder plan)
    {
        plan.MapGet("", async (ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) => Results.Ok(await plans.GetAsync(user.MemberId(), ct)))
            .WithName("GetMuseumSparkPlan").WithSummary("The member's trips, notes, membership cards and visits.")
            .Produces<Plan>().Produces(Status401Unauthorized);

        plan.MapPut("/trips/{tripId}", async (string tripId, TripInput input, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
            Answer(await plans.SaveTripAsync(user.MemberId(), tripId, input, ct)))
            .WithName("SaveMuseumSparkTrip").WithSummary("Save a whole trip. An old version is refused with the newest one.")
            .WithMetadata(new RequestSizeLimitAttribute(512 * 1024))
            .Produces<PlanTrip>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound).Produces<PlanTrip>(Status409Conflict);
        plan.MapDelete("/trips/{tripId}", async (string tripId, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
        {
            await plans.RemoveTripAsync(user.MemberId(), tripId, ct);
            return Results.NoContent();
        }).WithName("RemoveMuseumSparkTrip").WithSummary("Delete a trip. Also answers 204 if it is not there.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized);

        plan.MapPost("/notes", async (NoteList input, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
            Results.Ok(await plans.AddNotesAsync(user.MemberId(), input, ct)))
            .WithName("AddMuseumSparkNotes").WithSummary("Add up to 100 notes. Those that are already there stay as they are.")
            .WithMetadata(new RequestSizeLimitAttribute(2 * 1024 * 1024))
            .Produces<List<PlanNote>>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        plan.MapPut("/notes/{noteId}", async (string noteId, NoteInput input, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
            Answer(await plans.SaveNoteAsync(user.MemberId(), noteId, input, ct)))
            .WithName("SaveMuseumSparkNote").WithSummary("Save a note. An old version is refused with the newest one.")
            .WithMetadata(new RequestSizeLimitAttribute(64 * 1024))
            .Produces<PlanNote>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound).Produces<PlanNote>(Status409Conflict);
        plan.MapDelete("/notes/{noteId}", async (string noteId, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
        {
            await plans.RemoveNoteAsync(user.MemberId(), noteId, ct);
            return Results.NoContent();
        }).WithName("RemoveMuseumSparkNote").WithSummary("Delete a note. Also answers 204 if it is not there.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized);

        plan.MapPut("/cards", async (CardList input, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
        {
            await plans.SaveCardsAsync(user.MemberId(), input, ct);
            return Results.NoContent();
        }).WithName("SaveMuseumSparkCards").WithSummary("Replace the programs that the member's card is in.")
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .Produces(Status204NoContent).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);

        plan.MapPost("/visits", async (VisitList input, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
            Results.Ok(await plans.AddVisitsAsync(user.MemberId(), input, ct)))
            .WithName("AddMuseumSparkVisits").WithSummary("Add up to 100 visits. A museum that is already visited keeps its date.")
            .WithMetadata(new RequestSizeLimitAttribute(256 * 1024))
            .Produces<List<PlanVisit>>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        plan.MapPut("/visits/{museumId}", async (string museumId, VisitInput input, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
            Results.Ok(await plans.SaveVisitAsync(user.MemberId(), museumId, input, ct)))
            .WithName("SaveMuseumSparkVisit").WithSummary("Mark a museum as visited, or change the date.")
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .Produces<PlanVisit>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        plan.MapDelete("/visits/{museumId}", async (string museumId, ClaimsPrincipal user, MuseumSparkPlans plans, CancellationToken ct) =>
        {
            await plans.RemoveVisitAsync(user.MemberId(), museumId, ct);
            return Results.NoContent();
        }).WithName("RemoveMuseumSparkVisit").WithSummary("The museum is not visited. Also answers 204 if it was not.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized);
    }

    private static IResult Answer<T>(PlanResult<T> result) => result.Saved ? Results.Ok(result.Current) : Results.Conflict(result.Current);
}

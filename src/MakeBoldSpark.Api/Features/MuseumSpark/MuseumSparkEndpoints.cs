using System.Security.Claims;
using MakeBoldSpark.Api.Features.Members;
using static Microsoft.AspNetCore.Http.StatusCodes;

namespace MakeBoldSpark.Api.Features.MuseumSpark;

/// <summary>Routes for members of museum.makeboldspark.com. Contract: system/contracts/museumspark-members.yaml.</summary>
public static class MuseumSparkEndpoints
{
    public static void MapMuseumSpark(this WebApplication app)
    {
        var (member, _) = app.MapMembers<MuseumSparkDbContext>();

        member.MapGet("/favorites", async (ClaimsPrincipal user, MuseumSparkFavorites favorites, CancellationToken ct) =>
            Results.Ok(await favorites.ListAsync(user.MemberId(), ct)))
            .WithName("ListMuseumSparkFavorites").Produces<List<FavoriteMuseum>>().Produces(Status401Unauthorized);
        member.MapPut("/favorites/{museumId}", async (string museumId, ClaimsPrincipal user, MuseumSparkFavorites favorites, CancellationToken ct) =>
        {
            await favorites.SaveAsync(user.MemberId(), museumId, ct);
            return Results.NoContent();
        }).WithName("SaveMuseumSparkFavorite").WithSummary("Save a museum. Saving it again changes nothing.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound).Produces<MemberNotice>(Status503ServiceUnavailable);
        member.MapDelete("/favorites/{museumId}", async (string museumId, ClaimsPrincipal user, MuseumSparkFavorites favorites, CancellationToken ct) =>
        {
            await favorites.RemoveAsync(user.MemberId(), museumId, ct);
            return Results.NoContent();
        }).WithName("RemoveMuseumSparkFavorite").WithSummary("Remove a museum. Also answers 204 if it was not saved.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized);
    }
}

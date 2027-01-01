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

        member.MapGroup("/plan").MapPlan();

        var art = member.MapGroup("/art");
        art.MapGet("/favorites", async (ClaimsPrincipal user, ArtworkFavorites favorites, CancellationToken ct) =>
            Results.Ok(await favorites.ListAsync(user.MemberId(), ct)))
            .WithName("ListMuseumSparkArtworks").Produces<List<FavoriteArtwork>>().Produces(Status401Unauthorized);
        art.MapPut("/favorites/{artworkId:int:min(1)}", async (int artworkId, ClaimsPrincipal user, ArtworkFavorites favorites, CancellationToken ct) =>
        {
            await favorites.SaveAsync(user.MemberId(), artworkId, ct);
            return Results.NoContent();
        }).WithName("SaveMuseumSparkArtwork").WithSummary("Save an artwork of the Art Institute of Chicago. Saving it again changes nothing.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound).Produces<MemberNotice>(Status503ServiceUnavailable);
        art.MapDelete("/favorites/{artworkId:int:min(1)}", async (int artworkId, ClaimsPrincipal user, ArtworkFavorites favorites, CancellationToken ct) =>
        {
            await favorites.RemoveAsync(user.MemberId(), artworkId, ct);
            return Results.NoContent();
        }).WithName("RemoveMuseumSparkArtwork").WithSummary("Remove an artwork. Also answers 204 if it was not saved.")
            .Produces(Status204NoContent).Produces(Status401Unauthorized);
        art.MapPost("/{artworkId:int:min(1)}/chat", async (int artworkId, ArtworkQuestion input, ClaimsPrincipal user, ArtworkChat chat, CancellationToken ct) =>
            Results.Ok(await chat.AskAsync(user.MemberId(), artworkId, input, ct)))
            .WithName("AskAboutMuseumSparkArtwork").WithSummary("Ask AI about an artwork. Nothing is stored.")
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(64 * 1024))
            .Produces<ArtworkReply>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized)
            .Produces<MemberNotice>(Status404NotFound).Produces<MemberNotice>(Status429TooManyRequests).Produces<MemberNotice>(Status503ServiceUnavailable);
    }

    public static IServiceCollection AddMuseumSpark(this IServiceCollection services)
    {
        services.AddScoped<MuseumSparkFavorites>();
        services.AddScoped<MuseumSparkPlans>();
        services.AddHttpClient<ArtInstitute>(ArtInstitute.Configure);
        services.AddScoped<ArtworkFavorites>();
        services.AddScoped<ArtworkChat>();
        services.AddSingleton<ArtworkChatLimiter>();
        return services;
    }
}

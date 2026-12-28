using System.Security.Claims;
using MakeBoldSpark.Api.Features.Members;
using static Microsoft.AspNetCore.Http.StatusCodes;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>Routes for support.makeboldspark.com and its administrators. Contract: system/contracts/supportspark.yaml.</summary>
public static class SupportSparkEndpoints
{
    public static void MapSupportSpark(this WebApplication app)
    {
        var (member, admin) = app.MapMembers<SupportSparkDbContext>();
        MapMember(member);
        MapAdmin(admin);
    }

    private static void MapMember(RouteGroupBuilder member)
    {
        member.MapGet("/conversations", async (ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.ConversationsAsync(user.MemberId(), ct)))
            .WithName("ListSupportSparkConversations").Produces<List<ConversationResponse>>().Produces(Status401Unauthorized);
        member.MapPost("/conversations", async (ConversationWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(user.MemberId(), input, ct);
            return Results.Created($"{MemberApp.SupportSpark.MemberRoute}/conversations/{created.Id}", created);
        }).WithName("CreateSupportSparkConversation").Produces<ConversationResponse>(Status201Created).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        member.MapGet("/conversations/{id:int}", async (int id, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.ConversationAsync(user.MemberId(), id, ct)))
            .WithName("GetSupportSparkConversation").Produces<ConversationResponse>().Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);
        member.MapDelete("/conversations/{id:int}", async (int id, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.DeleteConversationAsync(user.MemberId(), id, ct);
            return Results.NoContent();
        }).WithName("DeleteSupportSparkConversation").Produces(Status204NoContent).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);

        member.MapPost("/conversations/{id:int}/messages", async (int id, MessageWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.ReplyAsync(user.MemberId(), id, input, ct)))
            .WithName("AddSupportSparkMessage").Produces<ConversationResponse>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);
        member.MapDelete("/conversations/{id:int}/messages/{messageId:guid}", async (int id, Guid messageId, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.DeleteMessageAsync(user.MemberId(), id, messageId, ct);
            return Results.NoContent();
        }).WithName("DeleteSupportSparkMessage").Produces(Status204NoContent).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);
        member.MapPost("/conversations/{id:int}/messages/{messageId:guid}/report", async (int id, Guid messageId, ReportWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.ReportAsync(user.MemberId(), id, messageId, input, ct);
            return Results.StatusCode(Status202Accepted);
        }).WithName("ReportSupportSparkMessage").Produces(Status202Accepted).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);

        member.MapPost("/images", async (HttpRequest request, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            var image = await service.UploadAsync(user.MemberId(), request.Body, ct);
            return Results.Created(image.Url, image);
        }).WithName("UploadSupportSparkImage").WithSummary("One picture, up to 5 MB, as the raw request body.")
            .Accepts<byte[]>("image/jpeg", "image/png", "image/gif", "image/webp").Produces<ImageResponse>(Status201Created)
            .Produces(Status401Unauthorized).Produces<MemberNotice>(Status409Conflict).Produces<MemberNotice>(Status413PayloadTooLarge).Produces<MemberNotice>(Status415UnsupportedMediaType);
        member.MapGet("/images/{imageId:guid}", async (Guid imageId, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            var (data, contentType) = await service.ImageAsync(user.MemberId(), imageId, ct);
            return Results.Bytes(data, contentType);
        }).WithName("GetSupportSparkImage").Produces(Status200OK).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);

        member.MapGet("/supporters", async (ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.SupportersAsync(user.MemberId(), ct)))
            .WithName("ListSupportSparkSupporters").Produces<SupporterLists>().Produces(Status401Unauthorized);
        member.MapPost("/supporters/invite", async (InvitationWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Json(await service.InviteAsync(user.MemberId(), input, ct), statusCode: Status201Created))
            .WithName("InviteSupportSparkSupporter").WithSummary("The answer is the same whether or not the address has an account. No email is sent.")
            .Produces<SupporterResponse>(Status201Created).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status409Conflict);
        member.MapPatch("/supporters/{id:int}/status", async (int id, InvitationAnswer input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.AnswerAsync(user.MemberId(), id, input, ct)))
            .WithName("AnswerSupportSparkInvitation").Produces<SupporterResponse>().Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound);
        member.MapDelete("/supporters/{id:int}", async (int id, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.RemoveSupporterAsync(user.MemberId(), id, ct);
            return Results.NoContent();
        }).WithName("RemoveSupportSparkSupporter").Produces(Status204NoContent).Produces(Status401Unauthorized).Produces<MemberNotice>(Status404NotFound).Produces<MemberNotice>(Status409Conflict);
    }

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("/reports", async (SupportSparkAdmin service, CancellationToken ct) => Results.Ok(await service.ReportsAsync(ct)))
            .WithName("ListSupportSparkReports").Produces<List<ReportResponse>>();
        admin.MapPost("/reports/{id:int}/resolve", async (int id, ReportResolution input, SupportSparkAdmin service, CancellationToken ct) =>
        {
            await service.ResolveAsync(id, input.RemoveMessage, ct);
            return Results.NoContent();
        }).WithName("ResolveSupportSparkReport").Produces(Status204NoContent).Produces<MemberNotice>(Status404NotFound);
    }
}

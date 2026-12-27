using System.Security.Claims;
using static Microsoft.AspNetCore.Http.StatusCodes;

namespace MakeBoldSpark.Api.Features.SupportSpark;

/// <summary>Routes for support.makeboldspark.com and its administrators. Contract: system/contracts/supportspark.yaml.</summary>
public static class SupportSparkEndpoints
{
    private const string CookieName = SupportSparkSessionHandler.CookieName;

    public static void MapSupportSpark(this WebApplication app)
    {
        var site = app.MapGroup(SupportSparkSetup.MemberRoute).RequireCors(SupportSparkSetup.CorsPolicy).WithTags("SupportSpark");
        MapSignIn(site.MapGroup("/auth").AllowAnonymous().RequireRateLimiting(SupportSparkSetup.AuthLimit));
        MapMember(site.MapGroup("").RequireAuthorization(SupportSparkSetup.MemberPolicy).RequireRateLimiting(SupportSparkSetup.MemberLimit));
        MapAdmin(app.MapGroup(SupportSparkSetup.AdminRoute).RequireAuthorization("AdminOnly").WithTags("SupportSpark Admin"));
    }

    private static void MapSignIn(RouteGroupBuilder auth)
    {
        auth.MapPost("/register", async (AccountRequest input, SupportSparkAccounts accounts, CancellationToken ct) =>
        {
            await accounts.RequestAsync(input, ct);
            return Results.Json(new SupportSparkNotice("Thank you. You can sign in once your account is approved."), statusCode: Status202Accepted);
        }).WithName("RequestSupportSparkAccount").WithSummary("Ask for an account. The answer is the same if the address already has one.")
            .Produces<SupportSparkNotice>(Status202Accepted).Produces<SupportSparkNotice>(Status400BadRequest);

        auth.MapPost("/login", async (SignInRequest input, HttpContext context, SupportSparkAccounts accounts, CancellationToken ct) =>
        {
            var (member, token) = await accounts.SignInAsync(input, ct);
            context.Response.Cookies.Append(CookieName, token, SupportSparkSessionHandler.Cookie(SupportSparkSessionHandler.Lifetime));
            return Results.Ok(member);
        }).WithName("SignInToSupportSpark").Produces<MemberResponse>().Produces<SupportSparkNotice>(Status401Unauthorized).Produces<SupportSparkNotice>(Status403Forbidden);

        auth.MapPost("/logout", async (HttpContext context, SupportSparkAccounts accounts, CancellationToken ct) =>
        {
            await accounts.SignOutAsync(context.Request.Cookies[CookieName], ct);
            ClearCookie(context);
            return Results.NoContent();
        }).WithName("SignOutOfSupportSpark").Produces(Status204NoContent);

        auth.MapPost("/reset", async (PasswordResetRequest input, SupportSparkAccounts accounts, CancellationToken ct) =>
        {
            await accounts.ResetAsync(input, ct);
            return Results.NoContent();
        }).WithName("ResetSupportSparkPassword").WithSummary("Set a new password with the one-time code an administrator created.")
            .Produces(Status204NoContent).Produces<SupportSparkNotice>(Status400BadRequest);
    }

    private static void MapMember(RouteGroupBuilder member)
    {
        member.MapGet("/auth/user", async (ClaimsPrincipal user, SupportSparkAccounts accounts, CancellationToken ct) =>
            Results.Ok(await accounts.CurrentAsync(Me(user), ct)))
            .WithName("GetSupportSparkMember").Produces<MemberResponse>().Produces(Status401Unauthorized);
        member.MapPost("/account/password", async (PasswordChangeRequest input, ClaimsPrincipal user, HttpContext context, SupportSparkAccounts accounts, CancellationToken ct) =>
        {
            await accounts.ChangePasswordAsync(Me(user), input, context.Request.Cookies[CookieName], ct);
            return Results.NoContent();
        }).WithName("ChangeSupportSparkPassword").Produces(Status204NoContent).Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        member.MapPost("/account/delete", async (AccountDeletionRequest input, ClaimsPrincipal user, HttpContext context, SupportSparkAccounts accounts, CancellationToken ct) =>
        {
            await accounts.DeleteAsync(Me(user), input, ct);
            ClearCookie(context);
            return Results.NoContent();
        }).WithName("DeleteSupportSparkAccount").WithSummary("Delete the account and everything it wrote.")
            .Produces(Status204NoContent).Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized);

        member.MapGet("/conversations", async (ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.ConversationsAsync(Me(user), ct)))
            .WithName("ListSupportSparkConversations").Produces<List<ConversationResponse>>().Produces(Status401Unauthorized);
        member.MapPost("/conversations", async (ConversationWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(Me(user), input, ct);
            return Results.Created($"{SupportSparkSetup.MemberRoute}/conversations/{created.Id}", created);
        }).WithName("CreateSupportSparkConversation").Produces<ConversationResponse>(Status201Created).Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        member.MapGet("/conversations/{id:int}", async (int id, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.ConversationAsync(Me(user), id, ct)))
            .WithName("GetSupportSparkConversation").Produces<ConversationResponse>().Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);
        member.MapDelete("/conversations/{id:int}", async (int id, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.DeleteConversationAsync(Me(user), id, ct);
            return Results.NoContent();
        }).WithName("DeleteSupportSparkConversation").Produces(Status204NoContent).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);

        member.MapPost("/conversations/{id:int}/messages", async (int id, MessageWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.ReplyAsync(Me(user), id, input, ct)))
            .WithName("AddSupportSparkMessage").Produces<ConversationResponse>().Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);
        member.MapDelete("/conversations/{id:int}/messages/{messageId:guid}", async (int id, Guid messageId, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.DeleteMessageAsync(Me(user), id, messageId, ct);
            return Results.NoContent();
        }).WithName("DeleteSupportSparkMessage").Produces(Status204NoContent).Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);
        member.MapPost("/conversations/{id:int}/messages/{messageId:guid}/report", async (int id, Guid messageId, ReportWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.ReportAsync(Me(user), id, messageId, input, ct);
            return Results.StatusCode(Status202Accepted);
        }).WithName("ReportSupportSparkMessage").Produces(Status202Accepted).Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);

        member.MapPost("/images", async (HttpRequest request, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            var image = await service.UploadAsync(Me(user), request.Body, ct);
            return Results.Created(image.Url, image);
        }).WithName("UploadSupportSparkImage").WithSummary("One picture, up to 5 MB, as the raw request body.")
            .Accepts<byte[]>("image/jpeg", "image/png", "image/gif", "image/webp").Produces<ImageResponse>(Status201Created)
            .Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status409Conflict).Produces<SupportSparkNotice>(Status413PayloadTooLarge).Produces<SupportSparkNotice>(Status415UnsupportedMediaType);
        member.MapGet("/images/{imageId:guid}", async (Guid imageId, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            var (data, contentType) = await service.ImageAsync(Me(user), imageId, ct);
            return Results.Bytes(data, contentType);
        }).WithName("GetSupportSparkImage").Produces(Status200OK).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);

        member.MapGet("/supporters", async (ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.SupportersAsync(Me(user), ct)))
            .WithName("ListSupportSparkSupporters").Produces<SupporterLists>().Produces(Status401Unauthorized);
        member.MapPost("/supporters/invite", async (InvitationWrite input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Json(await service.InviteAsync(Me(user), input, ct), statusCode: Status201Created))
            .WithName("InviteSupportSparkSupporter").WithSummary("The answer is the same whether or not the address has an account. No email is sent.")
            .Produces<SupporterResponse>(Status201Created).Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status409Conflict);
        member.MapPatch("/supporters/{id:int}/status", async (int id, InvitationAnswer input, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
            Results.Ok(await service.AnswerAsync(Me(user), id, input, ct)))
            .WithName("AnswerSupportSparkInvitation").Produces<SupporterResponse>().Produces<SupportSparkNotice>(Status400BadRequest).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound);
        member.MapDelete("/supporters/{id:int}", async (int id, ClaimsPrincipal user, SupportSparkService service, CancellationToken ct) =>
        {
            await service.RemoveSupporterAsync(Me(user), id, ct);
            return Results.NoContent();
        }).WithName("RemoveSupportSparkSupporter").Produces(Status204NoContent).Produces(Status401Unauthorized).Produces<SupportSparkNotice>(Status404NotFound).Produces<SupportSparkNotice>(Status409Conflict);
    }

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapGet("/accounts", async (SupportSparkAdmin service, CancellationToken ct) => Results.Ok(await service.AccountsAsync(ct)))
            .WithName("ListSupportSparkAccounts").Produces<List<AccountResponse>>().Produces(Status401Unauthorized).Produces(Status403Forbidden);
        admin.MapPost("/accounts/{accountId:guid}/approve", async (Guid accountId, SupportSparkAdmin service, CancellationToken ct) =>
        {
            await service.SetStatusAsync(accountId, MemberStatus.Active, ct);
            return Results.NoContent();
        }).WithName("ApproveSupportSparkAccount").Produces(Status204NoContent).Produces<SupportSparkNotice>(Status404NotFound);
        admin.MapPost("/accounts/{accountId:guid}/block", async (Guid accountId, SupportSparkAdmin service, CancellationToken ct) =>
        {
            await service.SetStatusAsync(accountId, MemberStatus.Blocked, ct);
            return Results.NoContent();
        }).WithName("BlockSupportSparkAccount").Produces(Status204NoContent).Produces<SupportSparkNotice>(Status404NotFound);
        admin.MapPost("/accounts/{accountId:guid}/reset-code", async (Guid accountId, SupportSparkAdmin service, CancellationToken ct) =>
            Results.Ok(await service.CreateResetCodeAsync(accountId, ct)))
            .WithName("CreateSupportSparkResetCode").WithSummary("One-time code, shown once and valid for 24 hours.")
            .Produces<ResetCodeResponse>().Produces<SupportSparkNotice>(Status404NotFound);
        admin.MapDelete("/accounts/{accountId:guid}", async (Guid accountId, SupportSparkAdmin service, CancellationToken ct) =>
        {
            await service.DeleteAccountAsync(accountId, ct);
            return Results.NoContent();
        }).WithName("RemoveSupportSparkAccount").Produces(Status204NoContent).Produces<SupportSparkNotice>(Status404NotFound);
        admin.MapGet("/reports", async (SupportSparkAdmin service, CancellationToken ct) => Results.Ok(await service.ReportsAsync(ct)))
            .WithName("ListSupportSparkReports").Produces<List<ReportResponse>>();
        admin.MapPost("/reports/{id:int}/resolve", async (int id, ReportResolution input, SupportSparkAdmin service, CancellationToken ct) =>
        {
            await service.ResolveAsync(id, input.RemoveMessage, ct);
            return Results.NoContent();
        }).WithName("ResolveSupportSparkReport").Produces(Status204NoContent).Produces<SupportSparkNotice>(Status404NotFound);
    }

    private static Guid Me(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static void ClearCookie(HttpContext context) =>
        context.Response.Cookies.Delete(CookieName, SupportSparkSessionHandler.Cookie(null));
}

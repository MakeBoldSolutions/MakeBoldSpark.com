using System.Security.Claims;
using static Microsoft.AspNetCore.Http.StatusCodes;

namespace MakeBoldSpark.Api.Features.Members;

/// <summary>The account routes every member app has. The app adds its own to the groups that are returned.</summary>
public static class MemberEndpoints
{
    public static (RouteGroupBuilder Member, RouteGroupBuilder Admin) MapMembers<TContext>(this WebApplication web) where TContext : MemberDbContext
    {
        var app = web.Services.GetRequiredService<MemberSite<TContext>>().App;
        var site = web.MapGroup(app.MemberRoute).RequireCors(app.CorsPolicy).WithTags(app.Name);
        MapSignIn<TContext>(site.MapGroup("/auth").AllowAnonymous().RequireRateLimiting(app.AuthLimit), app);
        var member = site.MapGroup("").RequireAuthorization(app.Policy).RequireRateLimiting(app.MemberLimit);
        MapAccount<TContext>(member, app);
        var admin = web.MapGroup(app.AdminRoute).RequireAuthorization("AdminOnly").WithTags($"{app.Name} Admin");
        MapAccounts<TContext>(admin, app);
        return (member, admin);
    }

    /// <summary>The signed-in member. Use only on routes that require the app's policy.</summary>
    public static Guid MemberId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static void MapSignIn<TContext>(RouteGroupBuilder auth, MemberApp app) where TContext : MemberDbContext
    {
        auth.MapPost("/register", async (AccountRequest input, MemberAccounts<TContext> accounts, CancellationToken ct) =>
        {
            await accounts.RequestAsync(input, ct);
            return Results.Json(new MemberNotice("Thank you. You can sign in once your account is approved."), statusCode: Status202Accepted);
        }).WithName($"Request{app.Name}Account").WithSummary("Ask for an account. The answer is the same if the address already has one.")
            .Produces<MemberNotice>(Status202Accepted).Produces<MemberNotice>(Status400BadRequest);

        auth.MapPost("/login", async (SignInRequest input, HttpContext context, MemberAccounts<TContext> accounts, CancellationToken ct) =>
        {
            var (member, token) = await accounts.SignInAsync(input, ct);
            context.Response.Cookies.Append(app.CookieName, token, MemberSessions.Cookie(app, MemberSessions.Lifetime));
            return Results.Ok(member);
        }).WithName($"SignInTo{app.Name}").Produces<MemberResponse>().Produces<MemberNotice>(Status401Unauthorized).Produces<MemberNotice>(Status403Forbidden);

        auth.MapPost("/logout", async (HttpContext context, MemberAccounts<TContext> accounts, CancellationToken ct) =>
        {
            await accounts.SignOutAsync(context.Request.Cookies[app.CookieName], ct);
            ClearCookie(context, app);
            return Results.NoContent();
        }).WithName($"SignOutOf{app.Name}").Produces(Status204NoContent);

        auth.MapPost("/reset", async (PasswordResetRequest input, MemberAccounts<TContext> accounts, CancellationToken ct) =>
        {
            await accounts.ResetAsync(input, ct);
            return Results.NoContent();
        }).WithName($"Reset{app.Name}Password").WithSummary("Set a new password with the one-time code an administrator created.")
            .Produces(Status204NoContent).Produces<MemberNotice>(Status400BadRequest);
    }

    private static void MapAccount<TContext>(RouteGroupBuilder member, MemberApp app) where TContext : MemberDbContext
    {
        member.MapGet("/auth/user", async (ClaimsPrincipal user, MemberAccounts<TContext> accounts, CancellationToken ct) =>
            Results.Ok(await accounts.CurrentAsync(user.MemberId(), ct)))
            .WithName($"Get{app.Name}Member").Produces<MemberResponse>().Produces(Status401Unauthorized);
        member.MapPost("/account/password", async (PasswordChangeRequest input, ClaimsPrincipal user, HttpContext context, MemberAccounts<TContext> accounts, CancellationToken ct) =>
        {
            await accounts.ChangePasswordAsync(user.MemberId(), input, context.Request.Cookies[app.CookieName], ct);
            return Results.NoContent();
        }).WithName($"Change{app.Name}Password").Produces(Status204NoContent).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);
        member.MapPost("/account/delete", async (AccountDeletionRequest input, ClaimsPrincipal user, HttpContext context, MemberAccounts<TContext> accounts, CancellationToken ct) =>
        {
            await accounts.DeleteAsync(user.MemberId(), input, ct);
            ClearCookie(context, app);
            return Results.NoContent();
        }).WithName($"Delete{app.Name}Account").WithSummary("Delete the account and everything in it.")
            .Produces(Status204NoContent).Produces<MemberNotice>(Status400BadRequest).Produces(Status401Unauthorized);
    }

    private static void MapAccounts<TContext>(RouteGroupBuilder admin, MemberApp app) where TContext : MemberDbContext
    {
        admin.MapGet("/accounts", async (MemberAdmin<TContext> service, CancellationToken ct) => Results.Ok(await service.AccountsAsync(ct)))
            .WithName($"List{app.Name}Accounts").Produces<List<AccountResponse>>().Produces(Status401Unauthorized).Produces(Status403Forbidden);
        admin.MapPost("/accounts/{accountId:guid}/approve", async (Guid accountId, MemberAdmin<TContext> service, CancellationToken ct) =>
        {
            await service.SetStatusAsync(accountId, MemberStatus.Active, ct);
            return Results.NoContent();
        }).WithName($"Approve{app.Name}Account").Produces(Status204NoContent).Produces<MemberNotice>(Status404NotFound);
        admin.MapPost("/accounts/{accountId:guid}/block", async (Guid accountId, MemberAdmin<TContext> service, CancellationToken ct) =>
        {
            await service.SetStatusAsync(accountId, MemberStatus.Blocked, ct);
            return Results.NoContent();
        }).WithName($"Block{app.Name}Account").Produces(Status204NoContent).Produces<MemberNotice>(Status404NotFound);
        admin.MapPost("/accounts/{accountId:guid}/reset-code", async (Guid accountId, MemberAdmin<TContext> service, CancellationToken ct) =>
            Results.Ok(await service.CreateResetCodeAsync(accountId, ct)))
            .WithName($"Create{app.Name}ResetCode").WithSummary("One-time code, shown once and valid for 24 hours.")
            .Produces<ResetCodeResponse>().Produces<MemberNotice>(Status404NotFound);
        admin.MapDelete("/accounts/{accountId:guid}", async (Guid accountId, MemberAdmin<TContext> service, CancellationToken ct) =>
        {
            await service.DeleteAccountAsync(accountId, ct);
            return Results.NoContent();
        }).WithName($"Remove{app.Name}Account").Produces(Status204NoContent).Produces<MemberNotice>(Status404NotFound);
    }

    private static void ClearCookie(HttpContext context, MemberApp app) =>
        context.Response.Cookies.Delete(app.CookieName, MemberSessions.Cookie(app, null));
}

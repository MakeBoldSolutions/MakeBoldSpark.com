using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MakeBoldSpark.Api.Features.SupportSpark;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MakeBoldSpark.Api.Tests.Features.SupportSpark;

[TestClass]
public class SupportSparkTests
{
    private const string Site = "https://support.makeboldspark.com";
    private const string Members = "/api/members/supportspark";
    private const string Admin = "/api/admin/supportspark";
    private const string Password = "a fictional passphrase";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private readonly MakeBoldSparkWebApplicationFactory baseFactory = new();
    private readonly TestClock clock = new();
    private string folder = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        await baseFactory.InitializeAsync();
        folder = Path.Combine(Path.GetTempPath(), "supportspark-" + Guid.NewGuid().ToString("N"));
        factory = Configure();
    }

    [TestCleanup]
    public async Task Cleanup()
    {
        await factory.DisposeAsync();
        await baseFactory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    private WebApplicationFactory<Program> Configure(params (string Key, string? Value)[] extra) => baseFactory.WithWebHostBuilder(host =>
    {
        host.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["SupportSpark:Enabled"] = "true",
                ["ConnectionStrings:SupportSpark"] = $"Data Source={Path.Combine(folder, "members.db")}",
            };
            foreach (var (key, value) in extra) values[key] = value;
            config.AddInMemoryCollection(values);
        });
        host.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock));
    });

    private HttpClient Browser(string? origin = Site)
    {
        var client = factory.CreateClient(new() { BaseAddress = new("https://localhost") });
        if (origin is not null) client.DefaultRequestHeaders.Add("Origin", origin);
        return client;
    }

    private HttpClient Administrator()
    {
        var client = Browser(origin: null);
        client.DefaultRequestHeaders.Add("X-Test-Claims", "Admin");
        return client;
    }

    private static Task<HttpResponseMessage> Register(HttpClient client, string email, string firstName, string password = Password) =>
        client.PostAsJsonAsync($"{Members}/auth/register", new { email, password, firstName, lastName = "Example", acceptPrivacy = true });

    private static Task<HttpResponseMessage> SignIn(HttpClient client, string email, string password = Password) =>
        client.PostAsJsonAsync($"{Members}/auth/login", new { email, password });

    private async Task<Guid> AccountId(string email)
    {
        var accounts = await Administrator().GetFromJsonAsync<List<AccountResponse>>($"{Admin}/accounts");
        return accounts!.Single(a => a.Email == email).Id;
    }

    /// <summary>Asks for an account, has it approved, and returns a signed-in browser.</summary>
    private async Task<HttpClient> Person(string name)
    {
        var (client, email) = (Browser(), $"{name}@example.com");
        await Expect(HttpStatusCode.Accepted, Register(client, email, name));
        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"{Admin}/accounts/{await AccountId(email)}/approve", null));
        await Expect(HttpStatusCode.OK, SignIn(client, email));
        return client;
    }

    private static async Task<HttpResponseMessage> Expect(HttpStatusCode status, Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.AreEqual(status, response.StatusCode, await response.Content.ReadAsStringAsync());
        return response;
    }

    private static async Task<T> Read<T>(HttpStatusCode status, Task<HttpResponseMessage> request) =>
        (await (await Expect(status, request)).Content.ReadFromJsonAsync<T>())!;

    private static Task<ConversationResponse> Publish(HttpClient client, string title = "First week", params Guid[] imageIds) =>
        Read<ConversationResponse>(HttpStatusCode.Created, client.PostAsJsonAsync($"{Members}/conversations", new { title, initialMessage = "Today was better.", imageIds }));

    private static async Task Support(HttpClient member, HttpClient supporter, string supporterEmail)
    {
        await Expect(HttpStatusCode.Created, member.PostAsJsonAsync($"{Members}/supporters/invite", new { email = supporterEmail }));
        var lists = await supporter.GetFromJsonAsync<SupporterLists>($"{Members}/supporters");
        await Expect(HttpStatusCode.OK, supporter.PatchAsJsonAsync($"{Members}/supporters/{lists!.Supporting.Single(s => s.Status == "pending").Id}/status", new { status = "accepted" }));
    }

    private static Task<HttpResponseMessage> Upload(HttpClient client, byte[] data, string type = "image/png")
    {
        var body = new ByteArrayContent(data);
        body.Headers.ContentType = new MediaTypeHeaderValue(type);
        return client.PostAsync($"{Members}/images", body);
    }

    // ---- Accounts ----

    [TestMethod]
    public async Task An_account_waits_for_approval_then_signs_in_with_a_protected_cookie()
    {
        var browser = Browser();
        await Expect(HttpStatusCode.Accepted, Register(browser, "ana@example.com", "Ana"));
        await Expect(HttpStatusCode.Forbidden, SignIn(browser, "ana@example.com"));
        await Expect(HttpStatusCode.Unauthorized, SignIn(browser, "ana@example.com", "the wrong password"));
        await Expect(HttpStatusCode.Unauthorized, browser.GetAsync($"{Members}/auth/user"));

        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"{Admin}/accounts/{await AccountId("ana@example.com")}/approve", null));
        var response = await Expect(HttpStatusCode.OK, SignIn(browser, " ANA@example.com "));
        var cookie = response.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        foreach (var part in new[] { "__secure-supportspark=", "httponly", "secure", "samesite=strict", $"path={Members}" }) Assert.Contains(part, cookie);
        Assert.IsTrue(response.Headers.CacheControl!.NoStore);
        var user = await browser.GetFromJsonAsync<JsonElement>($"{Members}/auth/user");
        Assert.AreEqual("Ana", user.GetProperty("firstName").GetString());
        Assert.EndsWith("Z", user.GetProperty("createdAt").GetString()!);
        Assert.IsFalse(user.EnumerateObject().Any(p => p.Name.Contains("password", StringComparison.OrdinalIgnoreCase)));

        await Expect(HttpStatusCode.NoContent, browser.PostAsync($"{Members}/auth/logout", null));
        await Expect(HttpStatusCode.Unauthorized, browser.GetAsync($"{Members}/auth/user"));
    }

    [TestMethod]
    public async Task Nothing_shows_whether_an_address_has_an_account()
    {
        var ana = await Person("ana");
        var known = await Expect(HttpStatusCode.Accepted, Register(Browser(), "ana@example.com", "Impostor", "another passphrase"));
        var unknown = await Expect(HttpStatusCode.Accepted, Register(Browser(), "new@example.com", "New"));
        Assert.AreEqual(await unknown.Content.ReadAsStringAsync(), await known.Content.ReadAsStringAsync());
        await Expect(HttpStatusCode.Unauthorized, SignIn(Browser(), "ana@example.com", "another passphrase"));

        var wrong = await Expect(HttpStatusCode.Unauthorized, SignIn(Browser(), "ana@example.com", "wrong"));
        var missing = await Expect(HttpStatusCode.Unauthorized, SignIn(Browser(), "nobody@example.com", "wrong"));
        Assert.AreEqual(await missing.Content.ReadAsStringAsync(), await wrong.Content.ReadAsStringAsync());

        await Person("ben");
        var registered = await Read<JsonElement>(HttpStatusCode.Created, ana.PostAsJsonAsync($"{Members}/supporters/invite", new { email = "ben@example.com" }));
        var stranger = await Read<JsonElement>(HttpStatusCode.Created, ana.PostAsJsonAsync($"{Members}/supporters/invite", new { email = "nobody@example.com" }));
        CollectionAssert.AreEqual(stranger.EnumerateObject().Select(p => p.Name).ToArray(), registered.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.AreEqual("", registered.GetProperty("supporterId").GetString());
    }

    [TestMethod]
    [DataRow("not-an-address", Password, "Ana", true)]
    [DataRow("ana@example.com", "too short", "Ana", true)]
    [DataRow("ana@example.com", Password, " ", true)]
    [DataRow("ana@example.com", Password, "Ana", false)]
    public async Task Incomplete_account_requests_are_refused(string email, string password, string firstName, bool acceptPrivacy) =>
        await Expect(HttpStatusCode.BadRequest, Browser().PostAsJsonAsync($"{Members}/auth/register", new { email, password, firstName, acceptPrivacy }));

    [TestMethod]
    public async Task Guessing_one_password_is_stopped()
    {
        for (var i = 0; i < 10; i++) await Expect(HttpStatusCode.Unauthorized, SignIn(Browser(), "ana@example.com", $"guess {i}"));
        await Expect(HttpStatusCode.TooManyRequests, SignIn(Browser(), "ANA@example.com", "guess 11"));
        await Expect(HttpStatusCode.Unauthorized, SignIn(Browser(), "ben@example.com", "guess"));
    }

    [TestMethod]
    public async Task Blocking_an_account_and_an_old_session_both_end_access()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, ana.GetAsync($"{Members}/auth/user"));
        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"{Admin}/accounts/{await AccountId("ana@example.com")}/block", null));
        await Expect(HttpStatusCode.Unauthorized, ana.GetAsync($"{Members}/auth/user"));
        await Expect(HttpStatusCode.Forbidden, SignIn(ana, "ana@example.com"));

        var ben = await Person("ben");
        clock.Advance(TimeSpan.FromDays(31));
        await Expect(HttpStatusCode.Unauthorized, ben.GetAsync($"{Members}/auth/user"));
    }

    [TestMethod]
    public async Task A_reset_code_works_once_for_a_day_and_ends_other_sessions()
    {
        var ana = await Person("ana");
        var id = await AccountId("ana@example.com");
        Task<ResetCodeResponse> NewCode() => Read<ResetCodeResponse>(HttpStatusCode.OK, Administrator().PostAsync($"{Admin}/accounts/{id}/reset-code", null));
        Task<HttpResponseMessage> Reset(string code, string newPassword) =>
            Browser().PostAsJsonAsync($"{Members}/auth/reset", new { email = "ana@example.com", code, newPassword });

        var expired = await NewCode();
        clock.Advance(TimeSpan.FromHours(25));
        await Expect(HttpStatusCode.BadRequest, Reset(expired.Code, "a brand new passphrase"));

        var code = (await NewCode()).Code;
        await Expect(HttpStatusCode.BadRequest, Reset("AAAA-AAAA-AAAA-AAAA", "a brand new passphrase"));
        await Expect(HttpStatusCode.NoContent, Reset(code.ToLowerInvariant().Replace('-', ' '), "a brand new passphrase"));
        await Expect(HttpStatusCode.BadRequest, Reset(code, "yet another passphrase"));
        await Expect(HttpStatusCode.Unauthorized, ana.GetAsync($"{Members}/auth/user"));
        await Expect(HttpStatusCode.Unauthorized, SignIn(Browser(), "ana@example.com"));
        await Expect(HttpStatusCode.OK, SignIn(Browser(), "ana@example.com", "a brand new passphrase"));
    }

    [TestMethod]
    public async Task Changing_the_password_keeps_this_browser_and_signs_out_the_others()
    {
        var ana = await Person("ana");
        var other = Browser();
        await Expect(HttpStatusCode.OK, SignIn(other, "ana@example.com"));
        await Expect(HttpStatusCode.BadRequest, ana.PostAsJsonAsync($"{Members}/account/password", new { currentPassword = "wrong", newPassword = "a brand new passphrase" }));
        await Expect(HttpStatusCode.NoContent, ana.PostAsJsonAsync($"{Members}/account/password", new { currentPassword = Password, newPassword = "a brand new passphrase" }));
        await Expect(HttpStatusCode.OK, ana.GetAsync($"{Members}/auth/user"));
        await Expect(HttpStatusCode.Unauthorized, other.GetAsync($"{Members}/auth/user"));
    }

    // ---- Boundaries ----

    [TestMethod]
    public async Task Member_and_administrator_credentials_do_not_cross()
    {
        var ana = await Person("ana");
        foreach (var route in new[] { $"{Admin}/accounts", $"{Admin}/reports", "/api/admin/health/deep", "/api/admin/makeboldspark/family-memories" })
            await Expect(HttpStatusCode.Unauthorized, ana.GetAsync(route));
        await Expect(HttpStatusCode.Unauthorized, Administrator().GetAsync($"{Members}/conversations"));
        await Expect(HttpStatusCode.Unauthorized, Browser().GetAsync($"{Members}/conversations"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("https://arrow.makeboldspark.com")]
    [DataRow("null")]
    public async Task Changes_must_come_from_the_SupportSpark_site(string? origin)
    {
        var ana = await Person("ana");
        ana.DefaultRequestHeaders.Remove("Origin");
        if (origin is not null) ana.DefaultRequestHeaders.Add("Origin", origin);
        await Expect(HttpStatusCode.Forbidden, ana.PostAsJsonAsync($"{Members}/conversations", new { title = "x", initialMessage = "x" }));
        await Expect(HttpStatusCode.Forbidden, ana.PostAsync($"{Members}/auth/logout", null));
        var read = await Expect(HttpStatusCode.OK, ana.GetAsync($"{Members}/conversations"));
        Assert.IsFalse(read.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.AreEqual("[]", await read.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task Browsers_may_call_only_from_the_SupportSpark_site()
    {
        async Task<HttpResponseMessage> Preflight(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, $"{Members}/conversations");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            request.Headers.Add("Access-Control-Request-Headers", "content-type");
            return await Browser(origin: null).SendAsync(request);
        }
        var allowed = await Preflight(Site);
        Assert.AreEqual(Site, allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.AreEqual("true", allowed.Headers.GetValues("Access-Control-Allow-Credentials").Single());
        Assert.IsFalse((await Preflight("https://arrow.makeboldspark.com")).Headers.Contains("Access-Control-Allow-Origin"));
        // The site must be able to read a refusal to explain it.
        var refused = await SignIn(Browser(), "nobody@example.com");
        Assert.AreEqual(Site, refused.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [TestMethod]
    [DataRow("SupportSpark:Enabled", "false")]
    [DataRow("ConnectionStrings:SupportSpark", "Data Source=\0bad")]
    public async Task While_off_or_broken_every_route_is_unavailable_and_the_rest_of_the_site_works(string key, string value)
    {
        await factory.DisposeAsync();
        factory = Configure((key, value));
        await Expect(HttpStatusCode.ServiceUnavailable, Browser().GetAsync($"{Members}/auth/user"));
        var refused = await Expect(HttpStatusCode.ServiceUnavailable, SignIn(Browser(), "ana@example.com"));
        Assert.AreEqual(Site, refused.Headers.GetValues("Access-Control-Allow-Origin").Single());
        await Expect(HttpStatusCode.ServiceUnavailable, Administrator().GetAsync($"{Admin}/accounts"));
        await Expect(HttpStatusCode.OK, Browser().GetAsync("/api/health"));
    }

    [TestMethod]
    public async Task Unreadable_requests_are_refused_without_details()
    {
        var response = await Expect(HttpStatusCode.BadRequest, Browser().PostAsync($"{Members}/auth/login", new StringContent("{", null, "application/json")));
        Assert.AreEqual("""{"message":"The request could not be read."}""", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task Logs_hold_no_addresses_text_members_or_record_numbers()
    {
        var ana = await Person("ana");
        var update = await Publish(ana, "Fictional private title");
        await ana.GetAsync($"{Members}/conversations/{update.Id}");
        string[] logs;
        lock (baseFactory.CapturedLogs) logs = [.. baseFactory.CapturedLogs];
        var requests = logs.Where(l => l.Contains("members/supportspark") && l.Contains("responded")).ToArray();
        Assert.IsTrue(requests.Any(l => l.Contains("conversations/{id:int}")));
        var all = string.Join('\n', logs);
        foreach (var secret in new[] { "ana@example.com", Password, "Fictional private title", "Today was better", update.MemberId.ToString() })
            Assert.DoesNotContain(secret, all, StringComparison.OrdinalIgnoreCase);
        Assert.IsFalse(requests.Any(l => l.Contains($"conversations/{update.Id} ")));
    }

    // ---- Updates, supporters and pictures ----

    [TestMethod]
    public async Task Only_accepted_supporters_can_read_and_support_is_one_way()
    {
        var (ana, ben, cal) = (await Person("ana"), await Person("ben"), await Person("cal"));
        var update = await Publish(ana);
        var bens = await Publish(ben, "Ben's own");
        await Expect(HttpStatusCode.Created, ana.PostAsJsonAsync($"{Members}/supporters/invite", new { email = "Ben@Example.com" }));
        await Expect(HttpStatusCode.Conflict, ana.PostAsJsonAsync($"{Members}/supporters/invite", new { email = "ben@example.com" }));
        await Expect(HttpStatusCode.BadRequest, ana.PostAsJsonAsync($"{Members}/supporters/invite", new { email = "ana@example.com" }));
        await Expect(HttpStatusCode.NotFound, ben.GetAsync($"{Members}/conversations/{update.Id}"));

        var invitation = (await ben.GetFromJsonAsync<SupporterLists>($"{Members}/supporters"))!.Supporting.Single();
        Assert.AreEqual("ana Example", invitation.MemberName);
        await Expect(HttpStatusCode.NotFound, ana.PatchAsJsonAsync($"{Members}/supporters/{invitation.Id}/status", new { status = "accepted" }));
        await Expect(HttpStatusCode.NotFound, cal.PatchAsJsonAsync($"{Members}/supporters/{invitation.Id}/status", new { status = "accepted" }));
        await Expect(HttpStatusCode.BadRequest, ben.PatchAsJsonAsync($"{Members}/supporters/{invitation.Id}/status", new { status = "pending" }));
        await Expect(HttpStatusCode.OK, ben.PatchAsJsonAsync($"{Members}/supporters/{invitation.Id}/status", new { status = "accepted" }));

        var replied = await Read<ConversationResponse>(HttpStatusCode.OK, ben.PostAsJsonAsync($"{Members}/conversations/{update.Id}/messages", new { content = "Thinking of you" }));
        CollectionAssert.AreEqual(new[] { "Today was better.", "Thinking of you" }, replied.Data.Messages.Select(m => m.Content).ToArray());
        Assert.HasCount(2, (await ben.GetFromJsonAsync<List<ConversationResponse>>($"{Members}/conversations"))!);
        Assert.HasCount(1, (await ana.GetFromJsonAsync<List<ConversationResponse>>($"{Members}/conversations"))!);
        await Expect(HttpStatusCode.NotFound, ana.GetAsync($"{Members}/conversations/{bens.Id}"));
        await Expect(HttpStatusCode.NotFound, cal.GetAsync($"{Members}/conversations/{update.Id}"));
        await Expect(HttpStatusCode.NotFound, cal.PostAsJsonAsync($"{Members}/conversations/{update.Id}/messages", new { content = "Hello" }));

        await Expect(HttpStatusCode.NotFound, cal.DeleteAsync($"{Members}/supporters/{invitation.Id}"));
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Members}/supporters/{invitation.Id}"));
        await Expect(HttpStatusCode.NotFound, ben.GetAsync($"{Members}/conversations/{update.Id}"));
    }

    [TestMethod]
    public async Task A_declined_invitation_cannot_be_sent_again()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        await Support(ana, ben, "ben@example.com");
        var id = (await ana.GetFromJsonAsync<SupporterLists>($"{Members}/supporters"))!.MySupporters.Single().Id;
        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{Members}/supporters/{id}"));
        await Expect(HttpStatusCode.Conflict, ana.DeleteAsync($"{Members}/supporters/{id}"));
        await Expect(HttpStatusCode.Conflict, ana.PostAsJsonAsync($"{Members}/supporters/invite", new { email = "ben@example.com" }));
        await Expect(HttpStatusCode.OK, ben.PatchAsJsonAsync($"{Members}/supporters/{id}/status", new { status = "accepted" }));
    }

    [TestMethod]
    public async Task Owners_and_authors_can_delete_and_nobody_else()
    {
        var (ana, ben, cal) = (await Person("ana"), await Person("ben"), await Person("cal"));
        await Support(ana, ben, "ben@example.com");
        await Support(ana, cal, "cal@example.com");
        var update = await Publish(ana);
        var messages = $"{Members}/conversations/{update.Id}/messages";
        var opening = update.Data.Messages.Single().Id;
        async Task<Guid> Reply(HttpClient client) =>
            (await Read<ConversationResponse>(HttpStatusCode.OK, client.PostAsJsonAsync(messages, new { content = "Reply" }))).Data.Messages[^1].Id;

        var first = await Reply(ben);
        await Expect(HttpStatusCode.NotFound, cal.DeleteAsync($"{messages}/{first}"));
        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{messages}/{first}"));
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{messages}/{await Reply(ben)}"));
        await Expect(HttpStatusCode.NotFound, ben.DeleteAsync($"{messages}/{opening}"));
        await Expect(HttpStatusCode.BadRequest, ana.DeleteAsync($"{messages}/{opening}"));
        await Expect(HttpStatusCode.NotFound, ben.DeleteAsync($"{Members}/conversations/{update.Id}"));
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Members}/conversations/{update.Id}"));
        await Expect(HttpStatusCode.NotFound, ana.GetAsync($"{Members}/conversations/{update.Id}"));
    }

    [TestMethod]
    public async Task Pictures_are_published_with_the_update_and_only_its_readers_see_them()
    {
        var (ana, ben, cal) = (await Person("ana"), await Person("ben"), await Person("cal"));
        await Support(ana, ben, "ben@example.com");
        var first = await Read<ImageResponse>(HttpStatusCode.Created, Upload(ana, Png));
        var second = await Read<ImageResponse>(HttpStatusCode.Created, Upload(ana, [.. "GIF89a"u8, 0]));
        await Expect(HttpStatusCode.NotFound, ben.GetAsync(first.Url));
        await Expect(HttpStatusCode.BadRequest, ben.PostAsJsonAsync($"{Members}/conversations", new { title = "x", initialMessage = "x", imageIds = new[] { first.Id } }));

        var update = await Publish(ana, "With pictures", second.Id, first.Id);
        CollectionAssert.AreEqual(new[] { second.Url, first.Url }, update.Data.Messages.Single().Images.ToArray());
        var picture = await Expect(HttpStatusCode.OK, ben.GetAsync(first.Url));
        Assert.AreEqual("image/png", picture.Content.Headers.ContentType!.MediaType);
        CollectionAssert.AreEqual(Png, await picture.Content.ReadAsByteArrayAsync());
        Assert.IsTrue(picture.Headers.CacheControl!.NoStore);
        Assert.AreEqual("same-site", picture.Headers.GetValues("Cross-Origin-Resource-Policy").Single());
        await Expect(HttpStatusCode.NotFound, cal.GetAsync(first.Url));
        await Expect(HttpStatusCode.Unauthorized, Browser().GetAsync(first.Url));

        // Already used, so it cannot be attached a second time; and only the owner adds pictures.
        await Expect(HttpStatusCode.BadRequest, ana.PostAsJsonAsync($"{Members}/conversations/{update.Id}/messages", new { content = "again", imageIds = new[] { first.Id } }));
        var bens = await Read<ImageResponse>(HttpStatusCode.Created, Upload(ben, Png));
        await Expect(HttpStatusCode.BadRequest, ben.PostAsJsonAsync($"{Members}/conversations/{update.Id}/messages", new { content = "mine", imageIds = new[] { bens.Id } }));

        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Members}/conversations/{update.Id}"));
        await Expect(HttpStatusCode.NotFound, ana.GetAsync(first.Url));
    }

    [TestMethod]
    public async Task Uploads_are_checked_by_content_and_size_and_abandoned_ones_are_removed()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.UnsupportedMediaType, Upload(ana, "<svg onload=alert(1)>"u8.ToArray()));
        await Expect(HttpStatusCode.UnsupportedMediaType, Upload(ana, Png, "text/html"));
        await Expect(HttpStatusCode.RequestEntityTooLarge, Upload(ana, [.. Png, .. new byte[SupportSparkService.MaxImageBytes]]));
        var abandoned = await Read<ImageResponse>(HttpStatusCode.Created, Upload(ana, Png));
        clock.Advance(TimeSpan.FromHours(25));
        await Expect(HttpStatusCode.Created, Upload(ana, Png));
        await Expect(HttpStatusCode.NotFound, ana.GetAsync(abandoned.Url));
    }

    [TestMethod]
    public async Task Deleting_an_account_deletes_everything_it_wrote()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        await Support(ana, ben, "ben@example.com");
        await Support(ben, ana, "ana@example.com");
        var image = await Read<ImageResponse>(HttpStatusCode.Created, Upload(ana, Png));
        await Publish(ana, "Ana's", image.Id);
        var bens = await Publish(ben, "Ben's");
        await Expect(HttpStatusCode.OK, ana.PostAsJsonAsync($"{Members}/conversations/{bens.Id}/messages", new { content = "From Ana" }));

        await Expect(HttpStatusCode.BadRequest, ana.PostAsJsonAsync($"{Members}/account/delete", new { password = "wrong" }));
        await Expect(HttpStatusCode.NoContent, ana.PostAsJsonAsync($"{Members}/account/delete", new { password = Password }));
        await Expect(HttpStatusCode.Unauthorized, ana.GetAsync($"{Members}/auth/user"));
        var left = (await ben.GetFromJsonAsync<List<ConversationResponse>>($"{Members}/conversations"))!.Single();
        Assert.AreEqual("Ben's", left.Title);
        Assert.HasCount(1, left.Data.Messages);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SupportSparkDbContext>();
        Assert.AreEqual(1, await db.Members.CountAsync());
        Assert.AreEqual(0, await db.Images.CountAsync());
        Assert.AreEqual(1, await db.Messages.CountAsync());
        Assert.AreEqual(1, await db.Sessions.CountAsync());
        Assert.AreEqual(0, await db.Supporters.CountAsync());
    }

    [TestMethod]
    public async Task A_report_survives_deletion_until_an_administrator_resolves_it()
    {
        var (ana, ben, cal) = (await Person("ana"), await Person("ben"), await Person("cal"));
        await Support(ana, ben, "ben@example.com");
        var update = await Publish(ana);
        var messages = $"{Members}/conversations/{update.Id}/messages";
        var reply = (await Read<ConversationResponse>(HttpStatusCode.OK, ben.PostAsJsonAsync(messages, new { content = "Fictional unkind words" }))).Data.Messages[^1].Id;
        await Expect(HttpStatusCode.NotFound, cal.PostAsJsonAsync($"{messages}/{reply}/report", new { reason = "Unkind" }));
        await Expect(HttpStatusCode.BadRequest, ana.PostAsJsonAsync($"{messages}/{reply}/report", new { reason = " " }));
        await Expect(HttpStatusCode.Accepted, ana.PostAsJsonAsync($"{messages}/{reply}/report", new { reason = "Unkind" }));
        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{messages}/{reply}"));
        await Expect(HttpStatusCode.Accepted, ben.PostAsJsonAsync($"{messages}/{update.Data.Messages[0].Id}/report", new { reason = "Mistake" }));

        var admin = Administrator();
        var reports = (await admin.GetFromJsonAsync<List<ReportResponse>>($"{Admin}/reports"))!;
        Assert.AreEqual("Fictional unkind words", reports[0].Text);
        Assert.AreEqual("ben Example", reports[0].AuthorName);
        await Expect(HttpStatusCode.NoContent, admin.PostAsJsonAsync($"{Admin}/reports/{reports[0].Id}/resolve", new { removeMessage = false }));
        await Expect(HttpStatusCode.OK, ana.GetAsync($"{Members}/conversations/{update.Id}"));
        await Expect(HttpStatusCode.NoContent, admin.PostAsJsonAsync($"{Admin}/reports/{reports[1].Id}/resolve", new { removeMessage = true }));
        await Expect(HttpStatusCode.NotFound, ana.GetAsync($"{Members}/conversations/{update.Id}"));
        Assert.HasCount(0, (await admin.GetFromJsonAsync<List<ReportResponse>>($"{Admin}/reports"))!);
    }

    [TestMethod]
    public async Task The_published_OpenAPI_document_matches_the_contract()
    {
        var document = await Browser().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var served = document.GetProperty("paths").EnumerateObject().Where(p => p.Name.Contains("/supportspark/"))
            .SelectMany(p => p.Value.EnumerateObject().Where(o => o.Value.TryGetProperty("operationId", out _)).Select(o => o.Value.GetProperty("operationId").GetString()!)).Order().ToArray();
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MakeBoldSpark.slnx"))) root = Path.GetDirectoryName(root)!;
        var contract = await File.ReadAllTextAsync(Path.Combine(root, ".knowledge", "system", "contracts", "supportspark.yaml"));
        var expected = System.Text.RegularExpressions.Regex.Matches(contract, @"operationId: (\w+)").Select(m => m.Groups[1].Value).Order().ToArray();
        CollectionAssert.AreEqual(expected, served);
    }

    private sealed class TestClock : TimeProvider
    {
        private TimeSpan offset;
        public void Advance(TimeSpan by) => offset += by;
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + offset;
    }
}

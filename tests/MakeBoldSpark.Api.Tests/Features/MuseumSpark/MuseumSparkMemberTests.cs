using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Features.Museums;
using MakeBoldSpark.Api.Features.MuseumSpark;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MakeBoldSpark.Api.Tests.Features.MuseumSpark;

/// <summary>The account rules shared with SupportSpark are tested in full there; here, that they hold for MuseumSpark too.</summary>
[TestClass]
public partial class MuseumSparkMemberTests
{
    private const string Site = "https://museum.makeboldspark.com";
    private const string SupportSite = "https://support.makeboldspark.com";
    private const string Members = "/api/members/museumspark";
    private const string Support = "/api/members/supportspark";
    private const string Admin = "/api/admin/museumspark";
    private const string Password = "a fictional passphrase";
    private const string Lacma = "usa-ca-los-angeles-lacma";
    private const string Barnes = "usa-pa-philadelphia-barnes-foundation";

    private readonly MakeBoldSparkWebApplicationFactory baseFactory = new();
    private string folder = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        await baseFactory.InitializeAsync();
        folder = Path.Combine(Path.GetTempPath(), "museumspark-" + Guid.NewGuid().ToString("N"));
        factory = Configure();
        await Museums(db => db.AddRange(Museum(Lacma, "LACMA"), Museum(Barnes, "Barnes Foundation")));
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
        host.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["MuseumSpark:Enabled"] = "true",
                ["SupportSpark:Enabled"] = "true",
                ["ConnectionStrings:MuseumSpark"] = $"Data Source={Path.Combine(folder, "museum-members.db")}",
                ["ConnectionStrings:SupportSpark"] = $"Data Source={Path.Combine(folder, "support-members.db")}",
                ["ConnectionStrings:Museums"] = $"Data Source={Path.Combine(folder, "museums.db")}",
            };
            foreach (var (key, value) in extra) values[key] = value;
            config.AddInMemoryCollection(values);
        }));

    private static Museum Museum(string id, string name) => new()
    {
        MuseumId = id, MuseumName = name, Country = "USA", StateProvince = "State", City = "City", MuseumType = "Art Museum", IsScored = false,
    };

    private async Task Museums(Action<MuseumDbContext> change)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MuseumDbContext>();
        change(db);
        await db.SaveChangesAsync();
    }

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

    private static async Task<HttpResponseMessage> Expect(HttpStatusCode status, Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.AreEqual(status, response.StatusCode, await response.Content.ReadAsStringAsync());
        return response;
    }

    private static Task<HttpResponseMessage> Register(HttpClient client, string name, string app = Members) =>
        client.PostAsJsonAsync($"{app}/auth/register", new { email = $"{name}@example.com", password = Password, firstName = name, acceptPrivacy = true });

    private static Task<HttpResponseMessage> SignIn(HttpClient client, string name, string app = Members) =>
        client.PostAsJsonAsync($"{app}/auth/login", new { email = $"{name}@example.com", password = Password });

    private async Task<Guid> AccountId(string name, string admin = Admin) =>
        (await Administrator().GetFromJsonAsync<List<AccountResponse>>($"{admin}/accounts"))!.Single(a => a.Email == $"{name}@example.com").Id;

    private async Task<HttpClient> Person(string name)
    {
        var client = Browser();
        await Expect(HttpStatusCode.Accepted, Register(client, name));
        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"{Admin}/accounts/{await AccountId(name)}/approve", null));
        await Expect(HttpStatusCode.OK, SignIn(client, name));
        return client;
    }

    private static Task<HttpResponseMessage> Save(HttpClient client, string museumId) => client.PutAsync($"{Members}/favorites/{museumId}", null);

    private static async Task<List<FavoriteMuseum>> Favorites(HttpClient client) =>
        (await client.GetFromJsonAsync<List<FavoriteMuseum>>($"{Members}/favorites"))!;

    // ---- Accounts and boundaries ----

    [TestMethod]
    public async Task An_account_waits_for_approval_then_signs_in_with_its_own_cookie()
    {
        var browser = Browser();
        await Expect(HttpStatusCode.Accepted, Register(browser, "ana"));
        await Expect(HttpStatusCode.Forbidden, SignIn(browser, "ana"));
        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"{Admin}/accounts/{await AccountId("ana")}/approve", null));
        var response = await Expect(HttpStatusCode.OK, SignIn(browser, "ana"));
        var cookie = response.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        foreach (var part in new[] { "__secure-museumspark=", "httponly", "secure", "samesite=strict", $"path={Members}" }) Assert.Contains(part, cookie);
        Assert.IsTrue(response.Headers.CacheControl!.NoStore);

        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"{Admin}/accounts/{await AccountId("ana")}/block", null));
        await Expect(HttpStatusCode.Unauthorized, browser.GetAsync($"{Members}/favorites"));
    }

    [TestMethod]
    public async Task Credentials_do_not_cross_between_the_two_apps_and_administration()
    {
        var ana = await Person("ana");
        // An account in one app is unknown in the other.
        var support = Browser(SupportSite);
        await Expect(HttpStatusCode.Unauthorized, SignIn(support, "ana", Support));
        await Expect(HttpStatusCode.Accepted, Register(support, "ben", Support));
        await Expect(HttpStatusCode.NoContent, Administrator().PostAsync($"/api/admin/supportspark/accounts/{await AccountId("ben", "/api/admin/supportspark")}/approve", null));
        var signedIn = await Expect(HttpStatusCode.OK, SignIn(support, "ben", Support));

        // Even with the session values sent under the other app's cookie name.
        static string Token(HttpResponseMessage response) => Regex.Match(response.Headers.GetValues("Set-Cookie").Single(), "=([0-9a-f]+);").Groups[1].Value;
        var museumToken = Token(await SignIn(Browser(), "ana"));
        var supportToken = Token(signedIn);
        foreach (var (route, cookie, expected) in new[]
        {
            ($"{Members}/favorites", $"__Secure-MuseumSpark={museumToken}", HttpStatusCode.OK),
            ($"{Members}/favorites", $"__Secure-MuseumSpark={supportToken}", HttpStatusCode.Unauthorized),
            ($"{Members}/favorites", $"__Secure-SupportSpark={supportToken}", HttpStatusCode.Unauthorized),
            ($"{Support}/conversations", $"__Secure-SupportSpark={supportToken}", HttpStatusCode.OK),
            ($"{Support}/conversations", $"__Secure-SupportSpark={museumToken}", HttpStatusCode.Unauthorized),
            ($"{Admin}/accounts", $"__Secure-MuseumSpark={museumToken}", HttpStatusCode.Unauthorized),
            ("/api/admin/supportspark/accounts", $"__Secure-MuseumSpark={museumToken}", HttpStatusCode.Unauthorized),
        })
        {
            using var client = factory.CreateClient(new() { BaseAddress = new("https://localhost"), HandleCookies = false });
            client.DefaultRequestHeaders.Add("Cookie", cookie);
            await Expect(expected, client.GetAsync(route));
        }
        await Expect(HttpStatusCode.Unauthorized, Administrator().GetAsync($"{Members}/favorites"));
        await Expect(HttpStatusCode.Unauthorized, Browser().GetAsync($"{Members}/favorites"));
        await Expect(HttpStatusCode.OK, ana.GetAsync($"{Members}/favorites"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(SupportSite)]
    [DataRow("null")]
    public async Task Changes_must_come_from_the_MuseumSpark_site(string? origin)
    {
        var ana = await Person("ana");
        ana.DefaultRequestHeaders.Remove("Origin");
        if (origin is not null) ana.DefaultRequestHeaders.Add("Origin", origin);
        await Expect(HttpStatusCode.Forbidden, Save(ana, Lacma));
        var read = await Expect(HttpStatusCode.OK, ana.GetAsync($"{Members}/favorites"));
        Assert.IsFalse(read.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.AreEqual("[]", await read.Content.ReadAsStringAsync());
    }

    [TestMethod]
    [DataRow("PUT")]
    [DataRow("DELETE")]
    public async Task Browsers_may_save_only_from_the_MuseumSpark_site(string method)
    {
        async Task<HttpResponseMessage> Preflight(string origin)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, $"{Members}/favorites/{Lacma}");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", method);
            return await Browser(origin: null).SendAsync(request);
        }
        var allowed = await Preflight(Site);
        Assert.AreEqual(Site, allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.AreEqual("true", allowed.Headers.GetValues("Access-Control-Allow-Credentials").Single());
        Assert.Contains(method, string.Join(',', allowed.Headers.GetValues("Access-Control-Allow-Methods")));
        Assert.IsFalse((await Preflight(SupportSite)).Headers.Contains("Access-Control-Allow-Origin"));
    }

    [TestMethod]
    [DataRow("MuseumSpark:Enabled", "false")]
    [DataRow("ConnectionStrings:MuseumSpark", "Data Source=\0bad")]
    public async Task While_off_or_broken_only_its_own_routes_are_unavailable(string key, string value)
    {
        await factory.DisposeAsync();
        factory = Configure((key, value));
        await Expect(HttpStatusCode.ServiceUnavailable, Browser().GetAsync($"{Members}/favorites"));
        await Expect(HttpStatusCode.ServiceUnavailable, Administrator().GetAsync($"{Admin}/accounts"));
        await Expect(HttpStatusCode.Unauthorized, Browser(SupportSite).GetAsync($"{Support}/auth/user"));
        await Expect(HttpStatusCode.OK, Browser().GetAsync("/api/public/museums"));
        await Expect(HttpStatusCode.OK, Browser().GetAsync("/api/health"));
    }

    [TestMethod]
    public async Task Accounts_are_off_until_they_are_enabled()
    {
        await factory.DisposeAsync();
        factory = Configure(("MuseumSpark:Enabled", null));
        await Expect(HttpStatusCode.ServiceUnavailable, Browser().GetAsync($"{Members}/favorites"));
    }

    // ---- Favorites ----

    [TestMethod]
    public async Task Favorites_are_saved_once_and_seen_on_another_device()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        await Expect(HttpStatusCode.NoContent, Save(ana, Barnes));
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));

        var other = Browser();
        await Expect(HttpStatusCode.OK, SignIn(other, "ana"));
        var favorites = await Favorites(other);
        CollectionAssert.AreEqual(new[] { "Barnes Foundation", "LACMA" }, favorites.Select(f => f.MuseumName).ToArray());
        Assert.IsTrue(favorites.All(f => f.Listed));

        await Expect(HttpStatusCode.NoContent, other.DeleteAsync($"{Members}/favorites/{Lacma}"));
        await Expect(HttpStatusCode.NoContent, other.DeleteAsync($"{Members}/favorites/{Lacma}"));
        Assert.AreEqual(Barnes, (await Favorites(ana)).Single().MuseumId);
    }

    [TestMethod]
    public async Task Saving_the_same_museum_at_the_same_moment_is_not_an_error()
    {
        var ana = await Person("ana");
        foreach (var response in await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Save(ana, Lacma))))
            Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        Assert.HasCount(1, await Favorites(ana));
    }

    [TestMethod]
    public async Task Members_do_not_see_or_change_each_others_favorites()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        Assert.HasCount(0, await Favorites(ben));
        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{Members}/favorites/{Lacma}"));
        Assert.HasCount(1, await Favorites(ana));
    }

    [TestMethod]
    public async Task Only_a_museum_that_was_imported_can_be_saved()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.NotFound, Save(ana, "usa-ny-new-york-not-a-museum"));
        await Expect(HttpStatusCode.NotFound, Save(ana, Lacma.ToUpperInvariant()));
        await Expect(HttpStatusCode.NotFound, Save(ana, "%3Cscript%3E"));
        Assert.HasCount(0, await Favorites(ana));
    }

    [TestMethod]
    public async Task A_removed_museum_stays_saved_under_its_old_name_and_a_renamed_one_shows_the_new_name()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        await Expect(HttpStatusCode.NoContent, Save(ana, Barnes));
        await Museums(db =>
        {
            db.Remove(db.Museums.Single(m => m.MuseumId == Lacma));
            db.Museums.Single(m => m.MuseumId == Barnes).MuseumName = "The Barnes";
        });

        var favorites = (await Favorites(ana)).ToDictionary(f => f.MuseumId);
        Assert.AreEqual(("LACMA", false), (favorites[Lacma].MuseumName, favorites[Lacma].Listed));
        Assert.AreEqual(("The Barnes", true), (favorites[Barnes].MuseumName, favorites[Barnes].Listed));
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma)); // still saved, so nothing to refuse
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Members}/favorites/{Lacma}"));
        await Expect(HttpStatusCode.NotFound, Save(ana, Lacma));
    }

    [TestMethod]
    public async Task Without_the_museum_database_favorites_can_be_read_and_removed_but_not_added()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        await factory.DisposeAsync();
        factory = Configure(("ConnectionStrings:Museums", ""));

        ana = Browser();
        await Expect(HttpStatusCode.OK, SignIn(ana, "ana"));
        var favorite = (await Favorites(ana)).Single();
        Assert.AreEqual(("LACMA", true), (favorite.MuseumName, favorite.Listed));
        await Expect(HttpStatusCode.ServiceUnavailable, Save(ana, Barnes));
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Members}/favorites/{Lacma}"));
    }

    [TestMethod]
    public async Task Deleting_an_account_deletes_its_favorites_and_sessions_only()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        await Expect(HttpStatusCode.NoContent, Save(ben, Lacma));
        await Expect(HttpStatusCode.NoContent, ana.PostAsJsonAsync($"{Members}/account/delete", new { password = Password }));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MuseumSparkDbContext>();
        Assert.AreEqual(1, await db.Members.CountAsync());
        Assert.AreEqual(1, await db.Favorites.CountAsync());
        Assert.AreEqual(1, await db.Sessions.CountAsync());
    }

    // ---- Privacy, storage and contract ----

    [TestMethod]
    public async Task Logs_and_administrators_do_not_show_who_saved_what()
    {
        var ana = await Person("ana");
        var id = await AccountId("ana");
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        await Expect(HttpStatusCode.NotFound, Save(ana, "a-museum-that-is-unknown"));
        string[] logs;
        lock (baseFactory.CapturedLogs) logs = [.. baseFactory.CapturedLogs];
        Assert.IsTrue(logs.Any(l => l.Contains("favorites/{museumId}") && l.Contains("responded")));
        var members = string.Join('\n', logs.Where(l => l.Contains("members/museumspark")));
        foreach (var secret in new[] { Lacma, "a-museum-that-is-unknown", id.ToString(), "ana@example.com" })
            Assert.DoesNotContain(secret, members, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ana@example.com", string.Join('\n', logs), StringComparison.OrdinalIgnoreCase);

        var accounts = await Administrator().GetStringAsync($"{Admin}/accounts");
        CollectionAssert.AreEquivalent(new[] { "id", "email", "name", "status", "createdAt" },
            JsonDocument.Parse(accounts).RootElement[0].EnumerateObject().Select(p => p.Name).ToArray());
    }

    [TestMethod]
    public void The_model_has_no_changes_without_a_migration()
    {
        using var scope = factory.Services.CreateScope();
        Assert.IsFalse(scope.ServiceProvider.GetRequiredService<MuseumSparkDbContext>().Database.HasPendingModelChanges());
    }

    [TestMethod]
    public async Task The_published_OpenAPI_document_and_favorites_match_the_contract()
    {
        var document = await Browser().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var served = document.GetProperty("paths").EnumerateObject().Where(p => p.Name.Contains("/museumspark/"))
            .SelectMany(p => p.Value.EnumerateObject().Where(o => o.Value.ValueKind == JsonValueKind.Object && o.Value.TryGetProperty("operationId", out _))
                .Select(o => $"{p.Name} {o.Name} {o.Value.GetProperty("operationId").GetString()}")).Order().ToArray();
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MakeBoldSpark.slnx"))) root = Path.GetDirectoryName(root)!;
        var contract = await File.ReadAllTextAsync(Path.Combine(root, ".knowledge", "system", "contracts", "museumspark-members.yaml"));
        var (path, method, expected) = ("", "", new List<string>());
        foreach (var line in contract.Split('\n'))
        {
            if (Regex.Match(line, @"^  (/\S+):") is { Success: true } p) path = p.Groups[1].Value;
            if (Regex.Match(line, @"^    (get|post|put|delete):") is { Success: true } m) method = m.Groups[1].Value;
            if (Regex.Match(line, @"operationId: (\w+)") is { Success: true } o) expected.Add($"{path} {method} {o.Groups[1].Value}");
        }
        CollectionAssert.AreEqual(expected.Order().ToArray(), served);

        var ana = await Person("ana");
        await Save(ana, Lacma);
        var favorite = (await ana.GetFromJsonAsync<JsonElement>($"{Members}/favorites"))[0];
        var required = Regex.Match(contract, @"FavoriteMuseum:[\s\S]*?required: \[(.*?)\]").Groups[1].Value.Split(", ");
        CollectionAssert.AreEquivalent(required, favorite.EnumerateObject().Select(f => f.Name).ToArray());
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Features.Museums;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MakeBoldSpark.Api.Tests.Features.Museums;

[TestClass]
public class MuseumTests
{
    private const string Public = "/api/public/museums";
    private const string Import = "/api/admin/museums/import";
    private const string Source = "https://museum.example/data.json";

    private readonly MakeBoldSparkWebApplicationFactory baseFactory = new();
    private readonly PublishedData published = new();
    private string folder = "";
    private WebApplicationFactory<Program> factory = null!;

    [TestInitialize]
    public async Task Initialize()
    {
        await baseFactory.InitializeAsync();
        folder = Path.Combine(Path.GetTempPath(), "museums-" + Guid.NewGuid().ToString("N"));
        factory = Configure();
        published.Museums(
            Museum("usa-ca-los-angeles-lacma", "Los Angeles County Museum of Art", "California", "Los Angeles", priority: 1, quality: 21),
            Museum("usa-ca-oakland-cafe-museum", "Café Museum", "California", "Oakland", type: "Specialty", domain: null),
            Museum("usa-md-baltimore-baltimore-museum-of-art", "Baltimore Museum of Art", "Maryland", "Baltimore", priority: 2, quality: 21),
            Museum("usa-pa-philadelphia-barnes-foundation", "Barnes Foundation", "Pennsylvania", "Philadelphia", priority: 2, quality: 22));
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
                ["ConnectionStrings:Museums"] = $"Data Source={Path.Combine(folder, "museums.db")}",
                ["Museums:SourceUrl"] = Source,
            };
            foreach (var (key, value) in extra) values[key] = value;
            config.AddInMemoryCollection(values);
        });
        host.ConfigureTestServices(services => services.AddHttpClient(MuseumImporter.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => published));
    });

    private static JsonObject Museum(string id, string name, string state, string city, int? priority = null, int? quality = null, string type = "Art Museum", string? domain = "Art") => new()
    {
        ["museum_id"] = id, ["museum_name"] = name, ["country"] = "USA", ["state_province"] = state, ["city"] = city,
        ["museum_type"] = type, ["primary_domain"] = domain, ["website"] = "https://example.org/", ["time_needed"] = "Half day",
        ["is_scored"] = priority is not null, ["priority_score"] = priority, ["overall_quality_score"] = quality,
        ["reputation"] = priority is null ? null : 0, ["collection_tier"] = priority is null ? null : 1,
        ["alternate_names"] = new JsonArray("Another name"), ["content_highlights"] = new JsonArray("Highlight"),
        ["content_description"] = "**Text**", ["place_id"] = "ChIJ", ["updated_at"] = "2026-03-14T20:12:07Z",
        // Fields the API must not keep.
        ["street_address"] = "1 Private Road", ["latitude"] = 34.06, ["longitude"] = -118.36, ["phone"] = "5550100",
        ["google_rating"] = 4.8, ["google_reviews"] = new JsonArray(new JsonObject { ["author_name"] = "Reviewer" }),
        ["row_notes_internal"] = "Internal note", ["a_future_field"] = "Not in the contract",
    };

    private HttpClient Client(string? role = null)
    {
        var client = factory.CreateClient();
        if (role is not null) client.DefaultRequestHeaders.Add("X-Test-Claims", role);
        return client;
    }

    private async Task<MuseumImportResult> RunImport(string query = "")
    {
        var response = await Client("Admin").PostAsync(Import + query, null);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MuseumImportResult>())!;
    }

    private async Task<string> RefusedImport(HttpStatusCode status, string query = "")
    {
        var response = await Client("Admin").PostAsync(Import + query, null);
        Assert.AreEqual(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()!;
    }

    private async Task<MuseumPage> List(string query = "") => (await Client().GetFromJsonAsync<MuseumPage>(Public + query))!;

    private async Task<string[]> Names(string query) => [.. (await List(query)).Results.Select(m => m.MuseumName)];

    // Listing

    [TestMethod]
    public async Task Before_the_first_import_the_list_is_empty()
    {
        var page = await List();
        Assert.AreEqual(0, page.Total);
        Assert.HasCount(0, page.Results);
    }

    [TestMethod]
    public async Task Filters_and_search_can_be_combined()
    {
        await RunImport();
        Assert.AreEqual(2, (await List("?state_province=california")).Total);
        CollectionAssert.AreEqual(new[] { "Los Angeles County Museum of Art" }, await Names("?state_province=California&q=ANGELES&is_scored=true"));
        CollectionAssert.AreEqual(new[] { "Café Museum" }, await Names("?is_scored=false&museum_type=Specialty"));
        Assert.AreEqual(3, (await List("?primary_domain=Art&reputation=0&collection_tier=1&country=USA")).Total);
        Assert.AreEqual(1, (await List("?city=Baltimore")).Total);
    }

    [TestMethod]
    [DataRow("cafe", 1)]
    [DataRow("CAFÉ", 1)]
    [DataRow("%", 0)]
    [DataRow("_", 0)]
    [DataRow("' OR 1=1 --", 0)]
    [DataRow("Another name", 0)]
    public async Task Search_text_is_only_text_and_ignores_accents(string text, int matches)
    {
        await RunImport();
        Assert.AreEqual(matches, (await List("?q=" + Uri.EscapeDataString(text))).Total);
    }

    [TestMethod]
    public async Task Museums_without_a_value_sort_last_in_both_directions()
    {
        await RunImport();
        CollectionAssert.AreEqual(new[] { "Los Angeles County Museum of Art", "Baltimore Museum of Art", "Barnes Foundation", "Café Museum" }, await Names("?sort=priority_score"));
        CollectionAssert.AreEqual(new[] { "Baltimore Museum of Art", "Barnes Foundation", "Los Angeles County Museum of Art", "Café Museum" }, await Names("?sort=priority_score&order=desc"));
        CollectionAssert.AreEqual(new[] { "Barnes Foundation", "Baltimore Museum of Art", "Los Angeles County Museum of Art", "Café Museum" }, await Names("?sort=overall_quality_score&order=desc"));
    }

    [TestMethod]
    public async Task Pages_do_not_overlap_and_report_the_total()
    {
        await RunImport();
        var first = await List("?sort=city&limit=3");
        var second = await List("?sort=city&limit=3&offset=3");
        Assert.AreEqual(4, first.Total);
        Assert.AreEqual(4, second.Total);
        Assert.AreEqual(4, first.Results.Concat(second.Results).Select(m => m.MuseumId).Distinct().Count());
        Assert.HasCount(0, (await List("?offset=100")).Results);
    }

    [TestMethod]
    [DataRow("limit", "201")]
    [DataRow("limit", "0")]
    [DataRow("limit", "many")]
    [DataRow("offset", "-1")]
    [DataRow("sort", "SearchText")]
    [DataRow("order", "sideways")]
    [DataRow("reputation", "4")]
    [DataRow("is_scored", "maybe")]
    public async Task A_wrong_parameter_is_named_in_the_answer(string name, string value)
    {
        var response = await Client().GetAsync($"{Public}?{name}={value}");
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.AreEqual(name, errors.EnumerateObject().Single().Name);
    }

    [TestMethod]
    public async Task Long_search_text_is_refused()
    {
        Assert.AreEqual(HttpStatusCode.BadRequest, (await Client().GetAsync($"{Public}?q={new string('a', 101)}")).StatusCode);
    }

    [TestMethod]
    public async Task Facets_count_the_museums_for_each_value()
    {
        await RunImport();
        var facets = (await Client().GetFromJsonAsync<MuseumFacets>($"{Public}/facets"))!;
        CollectionAssert.AreEqual(new[] { new MuseumFacet("California", 2), new("Maryland", 1), new("Pennsylvania", 1) }, facets.StateProvince);
        CollectionAssert.AreEqual(new[] { new MuseumFacet("Art", 3) }, facets.PrimaryDomain);
    }

    [TestMethod]
    public async Task An_unknown_museum_is_not_found()
    {
        await RunImport();
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync($"{Public}/usa-ca-nope")).StatusCode);
        // Waits for map positions that may be republished; see the spec.
        Assert.AreEqual(HttpStatusCode.NotFound, (await Client().GetAsync($"{Public}/nearby?latitude=1&longitude=1")).StatusCode);
    }

    // What leaves the server

    [TestMethod]
    public async Task Responses_contain_only_what_the_contract_names()
    {
        await RunImport();
        var contract = await Contract();
        var summary = Fields(contract, "MuseumSummary");
        var detail = summary.Concat(Fields(contract, "Museum")).ToDictionary();

        var list = await Client().GetFromJsonAsync<JsonElement>(Public);
        foreach (var museum in list.GetProperty("results").EnumerateArray()) Check(museum, summary);
        var one = await Client().GetFromJsonAsync<JsonElement>($"{Public}/usa-ca-los-angeles-lacma");
        Check(one, detail);
        Assert.AreEqual("Another name", one.GetProperty("alternate_names")[0].GetString());
        Assert.AreEqual(1, one.GetProperty("priority_score").GetInt32());

        // Missing values are left out, not returned as null or zero.
        var unscored = await Client().GetFromJsonAsync<JsonElement>($"{Public}/usa-ca-oakland-cafe-museum");
        Check(unscored, detail);
        Assert.IsFalse(unscored.TryGetProperty("reputation", out _));

        static void Check(JsonElement museum, Dictionary<string, string> fields)
        {
            foreach (var field in museum.EnumerateObject())
            {
                Assert.IsTrue(fields.TryGetValue(field.Name, out var type), $"{field.Name} is not in the contract");
                Assert.IsTrue(field.Value.ValueKind switch
                {
                    JsonValueKind.String => type is "string" or "MuseumId",
                    JsonValueKind.Number => type is "integer" or "number" or "Level",
                    JsonValueKind.True or JsonValueKind.False => type == "boolean",
                    JsonValueKind.Array => type == "array",
                    _ => false,
                }, $"{field.Name} is not a {type}");
            }
        }
    }

    [TestMethod]
    public async Task Every_contract_field_can_be_stored_and_nothing_else()
    {
        var contract = await Contract();
        var expected = Fields(contract, "MuseumSummary").Keys.Concat(Fields(contract, "Museum").Keys).Order().ToArray();
        var actual = JsonSerializer.SerializeToElement(new Museum { MuseumId = "", MuseumName = "", Country = "", StateProvince = "", City = "", MuseumType = "", IsScored = false })
            .EnumerateObject().Select(p => p.Name).Order().ToArray();
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public async Task Private_source_fields_are_not_stored()
    {
        await RunImport();
        await factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        var stored = string.Concat(Directory.GetFiles(folder).Select(file => Encoding.UTF8.GetString(File.ReadAllBytes(file))));
        StringAssert.Contains(stored, "Los Angeles County Museum of Art");
        foreach (var secret in new[] { "Private Road", "Reviewer", "Internal note", "5550100", "Not in the contract" })
            Assert.IsFalse(stored.Contains(secret), secret);
    }

    [TestMethod]
    public async Task Links_that_are_not_web_addresses_are_dropped()
    {
        var museum = Museum("usa-ca-x", "X", "California", "X");
        museum["tickets_url"] = "javascript:void(0);";
        museum["accessibility_url"] = "/relative";
        museum["open_hours_url"] = "http://example.org/hours";
        published.Museums(museum);
        await RunImport();
        var one = await Client().GetFromJsonAsync<JsonElement>($"{Public}/usa-ca-x");
        Assert.IsFalse(one.TryGetProperty("tickets_url", out _));
        Assert.IsFalse(one.TryGetProperty("accessibility_url", out _));
        Assert.AreEqual("http://example.org/hours", one.GetProperty("open_hours_url").GetString());
    }

    [TestMethod]
    public async Task Any_site_can_read_but_not_with_credentials_and_answers_can_be_cached()
    {
        var client = Client();
        client.DefaultRequestHeaders.Add("Origin", "https://another-site.example");
        var response = await client.GetAsync(Public);
        Assert.AreEqual("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.IsFalse(response.Headers.Contains("Access-Control-Allow-Credentials"));
        Assert.IsTrue(response.Headers.CacheControl!.Public);

        var wrong = await client.GetAsync($"{Public}?limit=0");
        Assert.IsNull(wrong.Headers.CacheControl);
        Assert.IsFalse((await client.PostAsync(Import, null)).Headers.Contains("Access-Control-Allow-Origin"));
    }

    [TestMethod]
    public async Task Too_many_requests_are_refused()
    {
        await factory.DisposeAsync();
        factory = Configure(("Museums:RequestsPerMinute", "2"));
        var client = Client();
        await client.GetAsync(Public);
        await client.GetAsync(Public);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, (await client.GetAsync(Public)).StatusCode);
    }

    // Importing

    [TestMethod]
    public async Task Only_an_administrator_can_import()
    {
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await Client().PostAsync(Import, null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await Client("Publisher").PostAsync(Import, null)).StatusCode);
        Assert.AreEqual(0, published.Requests);
    }

    [TestMethod]
    public async Task Importing_reports_changes_and_repeating_it_changes_nothing()
    {
        Assert.AreEqual(new MuseumImportResult("2026-12-28T00:00:00Z", 4, 0, 0, 0, 4), await RunImport());
        Assert.AreEqual(new MuseumImportResult("2026-12-28T00:00:00Z", 0, 0, 4, 0, 4), await RunImport());

        published.Change(museums =>
        {
            museums[0]!["museum_name"] = "LACMA";
            museums[1]!["content_highlights"] = new JsonArray("Highlight", "New");
            museums[2]!["google_rating"] = 1.0; // not a field of ours, so not a change
            museums.Add(Museum("usa-ak-anchorage-anchorage-museum", "Anchorage Museum", "Alaska", "Anchorage"));
        });
        Assert.AreEqual(new MuseumImportResult("2026-12-28T00:00:00Z", 1, 2, 2, 0, 5), await RunImport());
        CollectionAssert.AreEqual(new[] { "LACMA" }, await Names("?q=lacma"));
        Assert.HasCount(0, await Names("?q=county"));
        Assert.AreEqual(Source, published.LastAddress);
    }

    [TestMethod]
    public async Task Removing_many_museums_needs_confirmation()
    {
        await RunImport();
        published.Change(museums => museums.RemoveAt(0));
        StringAssert.Contains(await RefusedImport(HttpStatusCode.Conflict), "remove 1 of 4");
        Assert.AreEqual(4, (await List()).Total);
        Assert.AreEqual(1, (await RunImport("?confirm_removals=true")).Removed);
        Assert.AreEqual(3, (await List()).Total);
    }

    [TestMethod]
    public async Task Data_that_is_not_right_changes_nothing()
    {
        await RunImport();
        var before = await Client().GetStringAsync(Public);
        var valid = published.Body;

        await Refused("not json");
        await Refused("[]");
        await Refused("""{"generated_at":"2026-12-28","museums":[]}""");
        await Refused("""{"generated_at":"2026-12-28","museums":[null]}""");
        await Refused("""{"museums":[{"museum_id":"a"}]}""");
        await RefusedChange(m => m.Add(m[0]!.DeepClone()), "appears twice");
        await RefusedChange(m => m[1]!["museum_id"] = "../etc", "not a museum ID");
        await RefusedChange(m => m[1]!["museum_name"] = " ", "no name");
        await RefusedChange(m => m[1]!["reputation"] = 9, "reputation");
        await RefusedChange(m => m[1]!["status"] = "<b>", "status");
        await RefusedChange(m => m[1]!["priority_score"] = "high", "format");
        await RefusedChange(m => ((JsonObject)m[1]!).Remove("city"), "city");

        published.Status = HttpStatusCode.Redirect;
        StringAssert.Contains(await RefusedImport(HttpStatusCode.BadGateway), "302");
        published.Status = HttpStatusCode.OK;
        published.Failure = new HttpRequestException("no such host");
        await RefusedImport(HttpStatusCode.BadGateway);
        published.Failure = new TaskCanceledException("timed out");
        await RefusedImport(HttpStatusCode.BadGateway);

        Assert.AreEqual(before, await Client().GetStringAsync(Public));
        using var scope = factory.Services.CreateScope();
        var imports = await scope.ServiceProvider.GetRequiredService<MuseumDbContext>().Imports.OrderBy(i => i.Id).ToListAsync();
        Assert.IsNull(imports[0].Failure);
        Assert.AreEqual("test-user", imports[0].StartedBy);
        Assert.IsTrue(imports.Skip(1).All(i => i.Failure is not null));

        async Task Refused(string body)
        {
            published.Body = body;
            await RefusedImport(HttpStatusCode.BadGateway);
            published.Body = valid;
        }
        async Task RefusedChange(Action<JsonArray> change, string reason)
        {
            published.Change(change);
            StringAssert.Contains(await RefusedImport(HttpStatusCode.BadGateway), reason);
            published.Body = valid;
        }
    }

    [TestMethod]
    public async Task Data_that_is_too_large_is_refused()
    {
        published.Body = new string(' ', MuseumImporter.MaximumBytes + 1);
        await RefusedImport(HttpStatusCode.BadGateway);
    }

    [TestMethod]
    public async Task A_second_import_at_the_same_time_is_refused_and_readers_are_not_blocked()
    {
        await RunImport();
        published.Hold = new TaskCompletionSource();
        var first = Client("Admin").PostAsync(Import, null);
        await published.Started.Task.WaitAsync(TimeSpan.FromSeconds(20));
        StringAssert.Contains(await RefusedImport(HttpStatusCode.Conflict), "running");
        Assert.AreEqual(4, (await List()).Total);
        published.Hold.SetResult();
        Assert.AreEqual(HttpStatusCode.OK, (await first).StatusCode);
    }

    [TestMethod]
    public async Task The_source_must_be_an_HTTPS_address()
    {
        await factory.DisposeAsync();
        factory = Configure(("Museums:SourceUrl", "http://museum.example/data.json"));
        StringAssert.Contains(await RefusedImport(HttpStatusCode.BadGateway), "HTTPS");
        Assert.AreEqual(0, published.Requests);
    }

    // Hosting

    [TestMethod]
    public async Task Without_a_database_only_the_museum_routes_are_off()
    {
        await factory.DisposeAsync();
        factory = Configure(("ConnectionStrings:Museums", ""));
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, (await Client().GetAsync(Public)).StatusCode);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, (await Client("Admin").PostAsync(Import, null)).StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, (await Client().GetAsync("/api/health")).StatusCode);
    }

    [TestMethod]
    public async Task Museums_survive_a_restart()
    {
        await RunImport();
        await factory.DisposeAsync();
        factory = Configure();
        Assert.AreEqual(4, (await List()).Total);
    }

    [TestMethod]
    public async Task The_model_has_no_changes_without_a_migration()
    {
        using var scope = factory.Services.CreateScope();
        Assert.IsFalse(scope.ServiceProvider.GetRequiredService<MuseumDbContext>().Database.HasPendingModelChanges());
        await Task.CompletedTask;
    }

    [TestMethod]
    public async Task The_published_OpenAPI_document_matches_the_contract()
    {
        var document = await Client().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var served = document.GetProperty("paths").EnumerateObject().Where(p => Regex.IsMatch(p.Name, "/museums(/|$)"))
            .SelectMany(p => p.Value.EnumerateObject()).Where(o => o.Value.ValueKind == JsonValueKind.Object && o.Value.TryGetProperty("operationId", out _))
            .ToDictionary(o => o.Value.GetProperty("operationId").GetString()!, o => o.Value);
        var contract = await Contract();
        CollectionAssert.AreEqual(Regex.Matches(contract, @"operationId: (\w+)").Select(m => m.Groups[1].Value).Order().ToArray(), served.Keys.Order().ToArray());

        var list = contract[contract.IndexOf("operationId: ListMuseums", StringComparison.Ordinal)..contract.IndexOf("operationId: GetMuseumFacets", StringComparison.Ordinal)];
        var expected = Regex.Matches(list, @"name: (\w+)(?:, in: query|\s+in: query)").Select(m => m.Groups[1].Value).Order().ToArray();
        CollectionAssert.AreEqual(expected, served["ListMuseums"].GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString()).Order().ToArray());
    }

    private static async Task<string> Contract()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MakeBoldSpark.slnx"))) root = Path.GetDirectoryName(root)!;
        return (await File.ReadAllTextAsync(Path.Combine(root, ".knowledge", "system", "contracts", "museums.yaml"))).ReplaceLineEndings("\n");
    }

    /// <summary>The field names and types of one schema in the contract, which writes each field on its own line.</summary>
    private static Dictionary<string, string> Fields(string contract, string schema)
    {
        var block = Regex.Match(contract, $@"^    {schema}:\n((?:      .*\n)+)", RegexOptions.Multiline).Groups[1].Value;
        var fields = Regex.Matches(block, @"^ +(\w+): \{ (?:type: (\w+)|\$ref: '#/components/schemas/(\w+)')", RegexOptions.Multiline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
        Assert.IsGreaterThan(5, fields.Count);
        return fields;
    }

    /// <summary>Stands in for museum.makeboldspark.com.</summary>
    private sealed class PublishedData : HttpMessageHandler
    {
        public string Body { get; set; } = "";
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public Exception? Failure { get; set; }
        public TaskCompletionSource? Hold { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Requests { get; private set; }
        public string? LastAddress { get; private set; }

        public void Museums(params JsonObject[] museums) =>
            Body = new JsonObject { ["generated_at"] = "2026-12-28T00:00:00Z", ["museums"] = new JsonArray([.. museums]) }.ToJsonString();

        public void Change(Action<JsonArray> change)
        {
            var data = JsonNode.Parse(Body)!;
            change(data["museums"]!.AsArray());
            Body = data.ToJsonString();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            LastAddress = request.RequestUri!.ToString();
            if (Failure is not null) throw Failure;
            if (Hold is not null)
            {
                Started.TrySetResult();
                await Hold.Task.WaitAsync(ct);
            }
            return new(Status) { Content = new StringContent(Body, Encoding.UTF8, "application/json") };
        }

        protected override void Dispose(bool disposing) { } // shared between hosts in one test
    }
}

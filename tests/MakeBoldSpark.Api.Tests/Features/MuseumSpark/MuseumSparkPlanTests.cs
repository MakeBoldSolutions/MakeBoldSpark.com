using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using MakeBoldSpark.Api.Features.MuseumSpark;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace MakeBoldSpark.Api.Tests.Features.MuseumSpark;

/// <summary>Trips, notes and membership cards of members.</summary>
public partial class MuseumSparkMemberTests
{
    private const string Plan = Members + "/plan";
    private const string Trip = "3f0c8f0e-0000-4000-8000-000000000001";

    private static JsonObject Stop(string id, int day = 1) =>
        new() { ["type"] = "museum", ["museum_id"] = id, ["museum_name"] = $"Name of {id}", ["day"] = day, ["minutes"] = day == 1 ? 90 : null };

    private static JsonObject NewTrip(int version = 0, string name = "Ohio <b>weekend</b>") => new()
    {
        ["version"] = version, ["format"] = 1, ["name"] = name, ["start_date"] = "2027-05-01", ["start_town"] = "Pittsburgh, PA", ["note"] = "Bring\nboots 🥾",
        ["days"] = new JsonArray(new JsonObject { ["night_town"] = "" }, new JsonObject { ["night_town"] = "Erie, PA" }),
        ["stops"] = new JsonArray(Stop(Barnes), Stop("usa-not-imported"), Stop(Lacma, 0)), ["done"] = new JsonArray("note-1"),
    };

    private static JsonObject NewNote(string text = "Park behind the museum", int version = 0) =>
        new() { ["version"] = version, ["museum_id"] = Lacma, ["museum_name"] = "LACMA", ["kind"] = "practical", ["text"] = text };

    private static Task<HttpResponseMessage> PutTrip(HttpClient client, JsonObject trip, string id = Trip) => client.PutAsJsonAsync($"{Plan}/trips/{id}", trip);
    private static Task<HttpResponseMessage> PutNote(HttpClient client, JsonObject note, string id = "note-1") => client.PutAsJsonAsync($"{Plan}/notes/{id}", note);
    private static async Task<JsonObject> Read(HttpResponseMessage response) => (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    private static async Task<JsonObject> PlanOf(HttpClient client) => (await client.GetFromJsonAsync<JsonObject>(Plan))!;

    private async Task<HttpClient> SecondDevice(string name)
    {
        var client = Browser();
        await Expect(HttpStatusCode.OK, SignIn(client, name));
        return client;
    }

    [TestMethod]
    public async Task A_trip_and_its_notes_are_the_same_on_another_device()
    {
        var ana = await Person("ana");
        Assert.AreEqual("""{"trips":[],"notes":[],"cards":[]}""", await ana.GetStringAsync(Plan));
        var saved = await Read(await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip())));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote()));
        await Expect(HttpStatusCode.NoContent, ana.PutAsJsonAsync($"{Plan}/cards", new { cards = new[] { "NARM", "Mod/Co" } }));

        var plan = await PlanOf(await SecondDevice("ana"));
        var trip = plan["trips"]!.AsArray().Single()!.AsObject();
        Assert.IsTrue(JsonNode.DeepEquals(saved, trip));
        Assert.AreEqual((Trip, 1), (trip["id"]!.GetValue<string>(), trip["version"]!.GetValue<int>()));
        foreach (var (name, value) in NewTrip(version: 1)) Assert.IsTrue(JsonNode.DeepEquals(value, trip[name]), name);
        var note = NewNote(version: 1);
        note["id"] = "note-1";
        Assert.IsTrue(JsonNode.DeepEquals(note, plan["notes"]!.AsArray().Single()));
        Assert.AreEqual("""["NARM","Mod/Co"]""", plan["cards"]!.ToJsonString());
    }

    [TestMethod]
    public async Task An_old_version_is_refused_with_the_newest_and_changes_nothing()
    {
        var (phone, computer) = (await Person("ana"), await SecondDevice("ana"));
        await Expect(HttpStatusCode.OK, PutTrip(phone, NewTrip()));
        var changed = NewTrip(1, "Changed on the phone");
        changed["stops"]!.AsArray().RemoveAt(0);
        changed["days"]!.AsArray().RemoveAt(1);
        Assert.AreEqual(2, (await Read(await Expect(HttpStatusCode.OK, PutTrip(phone, changed))))["version"]!.GetValue<int>());

        foreach (var version in new[] { 0, 1, 3 })
        {
            var newest = await Read(await Expect(HttpStatusCode.Conflict, PutTrip(computer, NewTrip(version, "Changed on the computer"))));
            Assert.AreEqual(("Changed on the phone", 2), (newest["name"]!.GetValue<string>(), newest["version"]!.GetValue<int>()));
            Assert.HasCount(2, newest["stops"]!.AsArray());
            Assert.HasCount(1, newest["days"]!.AsArray());
        }
        // The phone got no answer and sends the same again
        Assert.AreEqual(2, (await Read(await Expect(HttpStatusCode.OK, PutTrip(phone, changed.DeepClone().AsObject()))))["version"]!.GetValue<int>());

        await Expect(HttpStatusCode.OK, PutNote(phone, NewNote()));
        await Expect(HttpStatusCode.OK, PutNote(phone, NewNote("From the phone", 1)));
        Assert.AreEqual("From the phone", (await Read(await Expect(HttpStatusCode.Conflict, PutNote(computer, NewNote("From the computer", 1)))))["text"]!.GetValue<string>());
        Assert.AreEqual("Changed on the phone", (await PlanOf(computer))["trips"]![0]!["name"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task Of_changes_at_the_same_moment_one_is_saved()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(n => PutTrip(ana, NewTrip(1, $"Number {n}"))));
        Assert.AreEqual(1, answers.Count(a => a.StatusCode == HttpStatusCode.OK));
        Assert.AreEqual(7, answers.Count(a => a.StatusCode == HttpStatusCode.Conflict));
        var trip = (await PlanOf(ana))["trips"]![0]!;
        Assert.AreEqual(2, trip["version"]!.GetValue<int>());
        Assert.HasCount(3, trip["stops"]!.AsArray());
    }

    [TestMethod]
    public async Task What_was_deleted_is_not_saved_again_by_an_older_page()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote()));
        foreach (var path in new[] { $"trips/{Trip}", "notes/note-1" })
        {
            await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Plan}/{path}"));
            await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Plan}/{path}"));
        }
        await Expect(HttpStatusCode.NotFound, PutTrip(ana, NewTrip(1)));
        await Expect(HttpStatusCode.NotFound, PutNote(ana, NewNote("Again", 1)));
        // Taking back a deletion adds it
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        Assert.HasCount(1, (await PlanOf(ana))["trips"]!.AsArray());
    }

    [TestMethod]
    public async Task Members_do_not_see_change_or_notice_each_others_plans()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote()));
        await Expect(HttpStatusCode.NoContent, ana.PutAsJsonAsync($"{Plan}/cards", new { cards = new[] { "NARM" } }));
        var before = await ana.GetStringAsync(Plan);

        Assert.AreEqual("""{"trips":[],"notes":[],"cards":[]}""", await ben.GetStringAsync(Plan));
        // The same answers as for IDs that nobody has
        await Expect(HttpStatusCode.NotFound, PutTrip(ben, NewTrip(1)));
        await Expect(HttpStatusCode.NotFound, PutNote(ben, NewNote("Mine", 1)));
        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{Plan}/trips/{Trip}"));
        await Expect(HttpStatusCode.NoContent, ben.DeleteAsync($"{Plan}/notes/note-1"));
        Assert.AreEqual(1, (await Read(await Expect(HttpStatusCode.OK, PutTrip(ben, NewTrip(0, "Ben's")))))["version"]!.GetValue<int>());
        var moved = NewNote("Ben's");
        moved["id"] = "note-1";
        Assert.Contains("Ben", await (await Expect(HttpStatusCode.OK, ben.PostAsJsonAsync($"{Plan}/notes", new { notes = new[] { moved } }))).Content.ReadAsStringAsync());
        Assert.AreEqual(before, await ana.GetStringAsync(Plan));

        await Expect(HttpStatusCode.Unauthorized, Browser().GetAsync(Plan));
        await Expect(HttpStatusCode.Unauthorized, PutTrip(Browser(), NewTrip()));
        await Expect(HttpStatusCode.Unauthorized, Administrator().GetAsync(Plan));
    }

    [TestMethod]
    public async Task Moving_notes_keeps_their_order_and_twice_makes_no_second_one()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote("Written in the account"), "n-7"));
        JsonObject[] Notes(int from, int count) => [.. Enumerable.Range(from, count).Select(n => { var note = NewNote($"Text {n}"); note["id"] = $"n-{n}"; return note; })];
        Task<HttpResponseMessage> Move(JsonObject[] notes) => ana.PostAsJsonAsync($"{Plan}/notes", new { notes });
        var answer = await (await Expect(HttpStatusCode.OK, Move(Notes(0, 100)))).Content.ReadFromJsonAsync<JsonArray>();
        Assert.AreEqual("Written in the account", answer![7]!["text"]!.GetValue<string>());
        await Expect(HttpStatusCode.OK, Move(Notes(0, 100)));
        var ids = (await PlanOf(ana))["notes"]!.AsArray().Select(n => n!["id"]!.GetValue<string>()).ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(0, 100).Where(n => n != 7).Prepend(7).Select(n => $"n-{n}").ToArray(), ids);

        // All or none
        var wrong = Notes(200, 2);
        wrong[1]["kind"] = "secret";
        await Expect(HttpStatusCode.BadRequest, Move(wrong));
        await Expect(HttpStatusCode.BadRequest, Move(Notes(200, 101)));
        await Expect(HttpStatusCode.BadRequest, Move([]));
        await Expect(HttpStatusCode.BadRequest, Move([.. Notes(200, 1), .. Notes(200, 1)]));
        for (var from = 200; from < 2100; from += 100) await Expect(HttpStatusCode.OK, Move(Notes(from, 100)));
        await Expect(HttpStatusCode.BadRequest, Move(Notes(3000, 1)));
        await Expect(HttpStatusCode.BadRequest, PutNote(ana, NewNote(), "one-more"));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote("Changed", 1), "n-3"));
        Assert.HasCount(2000, (await PlanOf(ana))["notes"]!.AsArray());
    }

    [TestMethod]
    public async Task A_trip_that_makes_no_sense_is_refused()
    {
        var ana = await Person("ana");
        (string Name, JsonNode? Value)[] wrong =
        [
            ("format", 2), ("format", null), ("version", -1), ("name", ""), ("name", "  "), ("name", null), ("name", new string('x', 101)), ("start_date", "2027-02-30"), ("start_date", "soon"),
            ("start_town", null), ("start_town", new string('x', 101)), ("note", null), ("note", new string('x', 2001)), ("days", null), ("days", new JsonArray((JsonNode?)null)),
            ("days", new JsonArray([.. Enumerable.Range(0, 31).Select(_ => new JsonObject { ["night_town"] = "" })])),
            ("stops", null), ("stops", new JsonArray(Stop(Lacma), Stop(Lacma))), ("stops", new JsonArray(Stop(Lacma, 3))), ("stops", new JsonArray(Stop(Lacma, -1))), ("stops", new JsonArray(Stop("<script>"))),
            ("stops", new JsonArray(Stop("with-newline\n"))), ("stops", new JsonArray((JsonNode?)null)), ("stops", new JsonArray([.. Enumerable.Range(0, 101).Select(n => Stop($"m-{n}"))])),
            ("done", null), ("done", new JsonArray("not an id")), ("done", new JsonArray((JsonNode?)null)),
        ];
        foreach (var (name, value) in wrong)
        {
            var trip = NewTrip();
            trip[name] = value;
            var answer = await PutTrip(ana, trip);
            Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode, $"{name}: {value?.ToJsonString()}");
            Assert.IsFalse(string.IsNullOrEmpty((await Read(answer))["message"]!.GetValue<string>()));
        }
        foreach (var (name, value) in new (string, JsonNode?)[] { ("type", "hotel"), ("type", null), ("museum_name", ""), ("museum_name", null), ("minutes", 1441), ("minutes", -1) })
        {
            var trip = NewTrip();
            trip["stops"]![0]![name] = value;
            Assert.AreEqual(HttpStatusCode.BadRequest, (await PutTrip(ana, trip)).StatusCode, name);
        }
        await Expect(HttpStatusCode.BadRequest, PutTrip(ana, NewTrip(), "a%20b"));
        await Expect(HttpStatusCode.BadRequest, PutTrip(ana, NewTrip(), new string('x', 101)));
        foreach (var (name, value) in new (string, JsonNode?)[] { ("text", " "), ("text", null), ("text", new string('x', 2001)), ("kind", "x"), ("museum_id", "X"), ("museum_name", null), ("version", -1) })
        {
            var note = NewNote();
            note[name] = value;
            Assert.AreEqual(HttpStatusCode.BadRequest, (await PutNote(ana, note)).StatusCode, name);
        }
        foreach (var cards in new[] { null, [""], [null], [new string('x', 41)], Enumerable.Repeat<string?>("x", 21).ToArray() })
            await Expect(HttpStatusCode.BadRequest, ana.PutAsJsonAsync($"{Plan}/cards", new { cards }));
        Assert.AreEqual("""{"trips":[],"notes":[],"cards":[]}""", await ana.GetStringAsync(Plan));

        var full = NewTrip();
        full["stops"] = new JsonArray([.. Enumerable.Range(0, 100).Select(n => Stop($"m-{n}"))]);
        full["start_date"] = null;
        await Expect(HttpStatusCode.OK, PutTrip(ana, full));
        for (var n = 1; n < 100; n++) await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip(), $"t-{n}"));
        await Expect(HttpStatusCode.BadRequest, PutTrip(ana, NewTrip(), "t-100"));
        Assert.AreEqual("t-99", (await PlanOf(ana))["trips"]![0]!["id"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task Deleting_an_account_deletes_its_plans_and_an_import_changes_none()
    {
        var (ana, ben) = (await Person("ana"), await Person("ben"));
        foreach (var person in new[] { ana, ben })
        {
            await Expect(HttpStatusCode.OK, PutTrip(person, NewTrip()));
            await Expect(HttpStatusCode.OK, PutNote(person, NewNote()));
            await Expect(HttpStatusCode.NoContent, person.PutAsJsonAsync($"{Plan}/cards", new { cards = new[] { "NARM" } }));
        }
        var before = await ben.GetStringAsync(Plan);
        await Museums(db => db.RemoveRange(db.Museums));
        await Expect(HttpStatusCode.NoContent, ana.PostAsJsonAsync($"{Members}/account/delete", new { password = Password }));
        Assert.AreEqual(before, await ben.GetStringAsync(Plan));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MuseumSparkDbContext>();
        Assert.AreEqual((1, 2, 3, 1, 1), (await db.Trips.CountAsync(), await db.TripDays.CountAsync(), await db.TripStops.CountAsync(), await db.Notes.CountAsync(), await db.Cards.CountAsync()));
    }

    [TestMethod]
    public async Task Logs_do_not_show_trips_or_notes()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        await Expect(HttpStatusCode.Conflict, PutTrip(ana, NewTrip(5, "Secret name")));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote("Secret text"), "secret-note"));
        await Expect(HttpStatusCode.BadRequest, ana.PutAsync($"{Plan}/trips/{Trip}", new StringContent("""{"name":"Secret name","version":"x"}""", null, "application/json")));
        string logs;
        lock (baseFactory.CapturedLogs) logs = string.Join('\n', baseFactory.CapturedLogs);
        Assert.Contains("plan/trips/{tripId}", logs);
        foreach (var secret in new[] { Trip, "Secret", "weekend", "secret-note", "Erie", "usa-not-imported" }) Assert.DoesNotContain(secret, logs, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The logger that writes the files on the server. Unlike others, it lets ASP.NET's own address of a request take the place of a field with the same name.</summary>
    [TestMethod]
    public async Task The_log_files_do_not_show_what_was_opened()
    {
        var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var provider = new SerilogLoggerProvider(new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(new Lines(lines)).CreateLogger(), dispose: true);
        await factory.DisposeAsync();
        factory = Configure().WithWebHostBuilder(host => host.ConfigureServices(services => services.AddLogging(logging => logging.AddProvider(provider))));
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        await Expect(HttpStatusCode.NoContent, Save(ana, Lacma));
        var log = string.Join('\n', lines);
        Assert.Contains("plan/trips/{tripId}", log);
        foreach (var secret in new[] { Trip, Lacma }) Assert.DoesNotContain(secret, log);
    }

    private sealed class Lines(System.Collections.Concurrent.ConcurrentQueue<string> lines) : ILogEventSink
    {
        public void Emit(LogEvent entry) { if (entry.Level >= LogEventLevel.Information && !entry.Properties["SourceContext"].ToString().Contains("\"Microsoft")) lines.Enqueue(entry.RenderMessage()); }
    }

    [TestMethod]
    public async Task The_update_keeps_the_accounts_and_favorites_that_are_there()
    {
        var file = $"Data Source={Path.Combine(folder, "older.db")}";
        await using var db = new MuseumSparkDbContext(new DbContextOptionsBuilder<MuseumSparkDbContext>().UseSqlite(file).Options);
        await db.GetService<IMigrator>().MigrateAsync("ArtworkFavorites");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Members (Id, Email, NormalizedEmail, PasswordHash, FirstName, Status, CreatedUtc) VALUES ('A0000000-0000-4000-8000-000000000001', 'a@example.com', 'A@EXAMPLE.COM', 'x', 'Ana', 'Active', '2026-12-29 10:00:00');
            INSERT INTO Favorites (MemberId, MuseumId, MuseumName, SavedUtc) VALUES ('A0000000-0000-4000-8000-000000000001', 'lacma', 'LACMA', '2026-12-29 11:00:00');
            """);
        await db.Database.MigrateAsync();
        Assert.AreEqual("LACMA", (await db.Favorites.Include(f => f.Member).SingleAsync(f => f.Member.FirstName == "Ana")).MuseumName);
        Assert.AreEqual(0, await db.Trips.CountAsync());
    }

    [TestMethod]
    public async Task A_backup_brings_back_trips_and_notes()
    {
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote()));
        var before = await ana.GetStringAsync(Plan);
        var (live, backup) = (Path.Combine(folder, "museum-members.db"), Path.Combine(folder, "backup.db"));
        await using (SqliteConnection from = new($"Data Source={live}"), to = new($"Data Source={backup}"))
        {
            await from.OpenAsync();
            await to.OpenAsync();
            from.BackupDatabase(to);
        }
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Plan}/trips/{Trip}"));
        await Expect(HttpStatusCode.NoContent, ana.DeleteAsync($"{Plan}/notes/note-1"));

        await factory.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { live, live + "-wal", live + "-shm" }) File.Delete(file);
        File.Copy(backup, live);
        factory = Configure();
        Assert.AreEqual(before, await (await SecondDevice("ana")).GetStringAsync(Plan));
    }

    [TestMethod]
    public async Task Plans_match_the_contract()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "MakeBoldSpark.slnx"))) root = Path.GetDirectoryName(root)!;
        var contract = await File.ReadAllTextAsync(Path.Combine(root, ".knowledge", "system", "contracts", "museumspark-members.yaml"));
        var ana = await Person("ana");
        await Expect(HttpStatusCode.OK, PutTrip(ana, NewTrip()));
        await Expect(HttpStatusCode.OK, PutNote(ana, NewNote()));
        var plan = await PlanOf(ana);
        foreach (var (schema, value) in new[] { ("Plan", plan), ("Trip", plan["trips"]![0]), ("TripStop", plan["trips"]![0]!["stops"]![0]), ("Note", plan["notes"]![0]) })
        {
            var required = Regex.Match(contract, $@"\n    {schema}:[\s\S]*?required: \[(.*?)\]").Groups[1].Value.Split(", ");
            CollectionAssert.AreEquivalent(required, value!.AsObject().Select(p => p.Key).ToArray(), schema);
        }
    }
}

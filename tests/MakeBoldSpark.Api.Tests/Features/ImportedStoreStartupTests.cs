using System.Net;
using MakeBoldSpark.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using TriviaSpark.Domain.Entities;
using TriviaSpark.JShow.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.UserIdentity.Data;

namespace MakeBoldSpark.Api.Tests.Features;

[TestClass]
public sealed class ImportedStoreStartupTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "imported-stores-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    public async Task Startup_CreatesMissingAndEmptyStores_AndPreservesThemOnRestart()
    {
        // A request against a missing store leaves a zero-byte file behind.
        await File.WriteAllBytesAsync(Path.Combine(_directory, "identity.db"), []);

        await RunHostAsync(async services =>
        {
            await QueryAllAsync(services);
            var prompts = services.GetRequiredService<GPTDbContext>();
            prompts.DefinitionTypes.Add(new GPTDefinitionType { DefinitionType = "Keep me", Description = "Synthetic" });
            await prompts.SaveChangesAsync();
        });

        await RunHostAsync(async services =>
        {
            await QueryAllAsync(services);
            Assert.AreEqual(1, await services.GetRequiredService<GPTDbContext>().DefinitionTypes.CountAsync(type => type.DefinitionType == "Keep me"));
        });
    }

    [TestMethod]
    public async Task Startup_LeavesUnbaselinedStoreUnchanged_AndStillInitializesOthers()
    {
        var path = Path.Combine(_directory, "prompts.db");
        using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE ExistingUserContent (Id INTEGER PRIMARY KEY);";
            await command.ExecuteNonQueryAsync();
        }

        await RunHostAsync(async services =>
            Assert.AreEqual(0, await services.GetRequiredService<WebSparkUserContext>().Users.CountAsync()));

        using var retained = new SqliteConnection($"Data Source={path}");
        await retained.OpenAsync();
        using var query = retained.CreateCommand();
        query.CommandText = "SELECT group_concat(name) FROM sqlite_master WHERE type='table';";
        Assert.AreEqual("ExistingUserContent", await query.ExecuteScalarAsync());
    }

    [TestMethod]
    public async Task TriviaShows_ListDatabaseShows_WhenTheJsonFolderIsMissing()
    {
        await RunHostAsync(async (services, client) =>
        {
            var shows = services.GetRequiredService<JShowDbContext>();
            shows.JShows.Add(new JShowEntity { Id = "stored-show", Theme = "Stored Show", Description = "Synthetic", AirDate = "2026-01-01" });
            await shows.SaveChangesAsync();
            Assert.IsFalse(Directory.Exists(Path.Combine(_directory, "jshow")));

            var response = await client.GetAsync("/TriviaSpark/JShowMain");

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Stored Show");
        });
    }

    private Task RunHostAsync(Func<IServiceProvider, Task> verify) => RunHostAsync((services, _) => verify(services));

    private async Task RunHostAsync(Func<IServiceProvider, HttpClient, Task> verify)
    {
        var factory = new MakeBoldSparkWebApplicationFactory();
        await factory.InitializeAsync();
        try
        {
            using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("WebSpark:DataRoot", _directory));
            using var client = host.CreateClient();
            Assert.AreEqual(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
            using var scope = host.Services.CreateScope();
            await verify(scope.ServiceProvider, client);
        }
        finally { await factory.DisposeAsync(); }
    }

    private static async Task QueryAllAsync(IServiceProvider services)
    {
        await services.GetRequiredService<WebSparkUserContext>().Users.CountAsync();
        await services.GetRequiredService<GPTDbContext>().Definitions.CountAsync();
        await services.GetRequiredService<TriviaSparkDbContext>().Questions.CountAsync();
        await services.GetRequiredService<JShowDbContext>().JShows.CountAsync();
        await services.GetRequiredService<RecipeChatContext>().ChatSessions.CountAsync();
    }
}

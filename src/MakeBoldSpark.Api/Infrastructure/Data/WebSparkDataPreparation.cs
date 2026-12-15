using System.Text.Json;
using MakeBoldSpark.Core.Data;
using MakeBoldSpark.Recipe.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PromptSpark.Domain.Data;
using TriviaSpark.Domain.Entities;
using TriviaSpark.JShow.Data;
using WebSpark.Portal.Areas.RecipeSpark.Data;
using WebSpark.UserIdentity.Data;

namespace MakeBoldSpark.Api.Infrastructure.Data;

public sealed record PreparedStore(string Name, int Tables, bool Existing);

/// <summary>Explicit preparation for a new or copied data directory; startup reuses the same per-store rules when migrations are enabled.</summary>
public static class WebSparkDataPreparation
{
    public static async Task<IReadOnlyList<PreparedStore>> PrepareAsync(string directory, CancellationToken ct = default)
    {
        directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);
        string Connection(string file) => new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            { DataSource = Path.Combine(directory, file), ForeignKeys = true }.ToString();
        DbContextOptions<T> Options<T>(string file, bool legacySnapshot = false) where T : DbContext
        {
            var options = new DbContextOptionsBuilder<T>().UseSqlite(Connection(file));
            if (legacySnapshot) options.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));
            return options.Options;
        }
        var stores = new (string Name, DbContext Context)[]
        {
            ("content", new MakeBoldSparkDbContext(Options<MakeBoldSparkDbContext>("content.db"))),
            ("cms", new MakeBoldSparkCoreDbContext(Options<MakeBoldSparkCoreDbContext>("cms.db", true))),
            ("recipes", new RecipeDbContext(Options<RecipeDbContext>("recipes.db", true))),
            ("identity", new WebSparkUserContext(Options<WebSparkUserContext>("identity.db"))),
            ("prompts", new GPTDbContext(Options<GPTDbContext>("prompts.db"))),
            ("trivia", new TriviaSparkDbContext(Options<TriviaSparkDbContext>("trivia.db"))),
            ("jshow", new JShowDbContext(Options<JShowDbContext>("jshow.db"))),
            ("recipe-chat", new RecipeChatContext(Options<RecipeChatContext>("recipe-chat.db")))
        };
        var results = new List<PreparedStore>();
        try
        {
            foreach (var (name, context) in stores)
            {
                results.Add(await PrepareStoreAsync(name, context, ct));
            }
        }
        finally { foreach (var (_, context) in stores) await context.DisposeAsync(); }

        var settings = new
        {
            ConnectionStrings = new Dictionary<string, string>
            {
                ["DefaultConnection"] = Connection("content.db"), ["MakeBoldSparkConnection"] = Connection("cms.db"),
                ["RecipeConnection"] = Connection("recipes.db"), ["WebSparkIdentity"] = Connection("identity.db"),
                ["PromptSpark"] = Connection("prompts.db"), ["TriviaSpark"] = Connection("trivia.db"),
                ["JShow"] = Connection("jshow.db"), ["RecipeChat"] = Connection("recipe-chat.db")
            },
            WebSpark = new { DataRoot = directory },
            Database = new { ApplyMigrationsOnStartup = false, SeedOnStartup = false }
        };
        await File.WriteAllTextAsync(Path.Combine(directory, "webspark-data-settings.json"),
            JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }), ct);
        return results;
    }

    /// <summary>
    /// Creates an empty store from the current model, or migrates one that has matching history.
    /// Tables without their initial migration history are rejected, never stamped.
    /// </summary>
    internal static async Task<PreparedStore> PrepareStoreAsync(string name, DbContext context, CancellationToken ct)
    {
        await context.Database.OpenConnectionAsync(ct);
        try
        {
            var connection = context.Database.GetDbConnection();
            await using var inspect = connection.CreateCommand();
            inspect.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EF%';";
            var existing = Convert.ToInt32(await inspect.ExecuteScalarAsync(ct)) > 0;
            var migrations = context.Database.GetMigrations().ToArray();
            var applied = (await context.Database.GetAppliedMigrationsAsync(ct)).ToHashSet(StringComparer.Ordinal);
            if (!existing && applied.Count == 0)
            {
                // Several historical initial migrations intentionally have empty Up methods.
                // A genuinely empty store starts from today's model, then records that verified baseline.
                await context.Database.EnsureCreatedAsync(ct);
                await ValidateAsync(context, ct);
                if (migrations.Length > 0)
                {
                    var history = context.GetService<IHistoryRepository>();
                    await context.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript(), ct);
                    foreach (var migration in migrations)
                        await context.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(migration, "11.0.1")), ct);
                }
            }
            else if (migrations.Length == 0) await ValidateAsync(context, ct);
            else
            {
                // Existing tables with no matching history require a reviewed baseline, never an all-migrations stamp.
                if (existing && !applied.Contains(migrations[0]))
                    throw new InvalidOperationException($"The copied {name} store has existing tables without its initial migration history. Review and baseline that copied schema before continuing.");
                await context.Database.MigrateAsync(ct);
            }
            if (context is RecipeDbContext recipe)
                await DatabaseSetup.RepairRecipeConcurrencySchemaAsync(recipe, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, ct);
            await ValidateAsync(context, ct);
            return new PreparedStore(name, context.Model.GetRelationalModel().Tables.Count(), existing);
        }
        finally { await context.Database.CloseConnectionAsync(); }
    }

    private static async Task ValidateAsync(DbContext context, CancellationToken ct)
    {
        var connection = context.Database.GetDbConnection();
        foreach (var table in context.Model.GetRelationalModel().Tables)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT name FROM pragma_table_info($table);";
            var parameter = command.CreateParameter(); parameter.ParameterName = "$table"; parameter.Value = table.Name; command.Parameters.Add(parameter);
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var reader = await command.ExecuteReaderAsync(ct)) while (await reader.ReadAsync(ct)) columns.Add(reader.GetString(0));
            if (table.Columns.Any(column => !columns.Contains(column.Name)))
                throw new InvalidOperationException($"The prepared store is missing required columns in {table.Name}; review its migration history.");
        }
        await using var foreignKeys = connection.CreateCommand(); foreignKeys.CommandText = "PRAGMA foreign_key_check;";
        await using var violations = await foreignKeys.ExecuteReaderAsync(ct);
        if (await violations.ReadAsync(ct)) throw new InvalidOperationException("The copied store contains broken relationships.");
    }
}

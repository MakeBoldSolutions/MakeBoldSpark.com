using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PromptSpark.Domain.Data;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ModelSchemaMigrationTests
{
    [TestMethod]
    public async Task AdditiveUpDown_PreservesOldDefinitionAndHistory()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        // Historical migrations are empty baselines; deployed databases were created from the old model.
        using (var legacy = new LegacyContext(new DbContextOptionsBuilder<GPTDbContext>().UseSqlite(connection).Options))
            await legacy.Database.EnsureCreatedAsync();
        using var context = new GPTDbContext(new DbContextOptionsBuilder<GPTDbContext>().UseSqlite(connection).Options);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20240623140936_Emptycheck");
        using var insert = connection.CreateCommand();
        insert.CommandText = """
            INSERT INTO Definitions (DefinitionId,Created,Updated,GPTName,Description,OutputType,Prompt,PromptHash,DefinitionType,Role,Model,Temperature)
            VALUES (8,'2024-01-01','2024-01-01','Pinned recipe','Old',0,'Private old prompt','','Recipe',0,'gpt-4o','0.8');
            """;
        await insert.ExecuteNonQueryAsync();
        await migrator.MigrateAsync();
        var definition = await context.Definitions.AsNoTracking().SingleAsync();
        definition.Model.Should().Be("gpt-4o");
        definition.Temperature.Should().Be("0.8");
        definition.ReasoningEffort.Should().BeNull();
        (await context.ModelMigrationBatches.CountAsync()).Should().Be(0);
        await migrator.MigrateAsync("20240623140936_Emptycheck");
        using var select = connection.CreateCommand();
        select.CommandText = "SELECT Model || '/' || Temperature FROM Definitions WHERE DefinitionId=8";
        (await select.ExecuteScalarAsync()).Should().Be("gpt-4o/0.8");
        using var tables = connection.CreateCommand();
        tables.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE name IN ('ModelMigrationBatches','ModelMigrationChanges')";
        (await tables.ExecuteScalarAsync()).Should().Be(0L);
    }

    private sealed class LegacyContext(DbContextOptions<GPTDbContext> options) : GPTDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            base.OnModelCreating(model);
            model.Ignore<ModelMigrationChange>();
            model.Ignore<ModelMigrationBatch>();
            model.Entity<GPTDefinition>().Ignore(x => x.ReasoningEffort).Ignore(x => x.Workload);
            model.Entity<GPTDefinitionResponse>().Ignore(x => x.RequestedModel).Ignore(x => x.EffectiveReasoningEffort);
        }
    }
}

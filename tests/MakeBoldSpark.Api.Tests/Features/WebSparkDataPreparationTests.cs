using MakeBoldSpark.Api.Infrastructure.Data;
using Microsoft.Data.Sqlite;

namespace MakeBoldSpark.Api.Tests.Features;

[TestClass]
public sealed class WebSparkDataPreparationTests
{
    [TestMethod]
    public async Task NewStores_HaveCompleteSchemas_AndPreparationPreservesCopiedRecords()
    {
        var directory = Path.Combine(Path.GetTempPath(), "webspark-preparation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var first = await WebSparkDataPreparation.PrepareAsync(directory);
            Assert.AreEqual(8, first.Count);
            Assert.IsTrue(first.All(store => !store.Existing && store.Tables > 0));
            using (var connection = new SqliteConnection($"Data Source={Path.Combine(directory, "recipes.db")}"))
            {
                await connection.OpenAsync();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO RecipeCategory (Id,Name,Comment,DisplayOrder,IsActive,DomainId,CreatedDate,UpdatedDate,Version) VALUES (71,'Synthetic category','Preserve me',0,1,1,'2026-01-01','2026-01-01',1);";
                await command.ExecuteNonQueryAsync();
            }
            var second = await WebSparkDataPreparation.PrepareAsync(directory);
            Assert.IsTrue(second.All(store => store.Existing));
            using var copied = new SqliteConnection($"Data Source={Path.Combine(directory, "recipes.db")}");
            await copied.OpenAsync();
            using var query = copied.CreateCommand(); query.CommandText = "SELECT Comment FROM RecipeCategory WHERE Id=71;";
            Assert.AreEqual("Preserve me", await query.ExecuteScalarAsync());
            Assert.IsTrue(File.Exists(Path.Combine(directory, "webspark-data-settings.json")));
        }
        finally { SqliteConnection.ClearAllPools(); Directory.Delete(directory, recursive: true); }
    }

    [TestMethod]
    public async Task ExistingUnbaselinedTables_AreRejectedWithoutStampingMigrationHistory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "webspark-unbaselined-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using (var connection = new SqliteConnection($"Data Source={Path.Combine(directory, "content.db")}"))
            {
                await connection.OpenAsync(); using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE ExistingUserContent (Id INTEGER PRIMARY KEY, Body TEXT); INSERT INTO ExistingUserContent VALUES (9,'Retain this record');";
                await command.ExecuteNonQueryAsync();
            }
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => WebSparkDataPreparation.PrepareAsync(directory));
            using var retained = new SqliteConnection($"Data Source={Path.Combine(directory, "content.db")}"); await retained.OpenAsync();
            using var query = retained.CreateCommand(); query.CommandText = "SELECT Body FROM ExistingUserContent WHERE Id=9;";
            Assert.AreEqual("Retain this record", await query.ExecuteScalarAsync());
        }
        finally { SqliteConnection.ClearAllPools(); Directory.Delete(directory, recursive: true); }
    }
}

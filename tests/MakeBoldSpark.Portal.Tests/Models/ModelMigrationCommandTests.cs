extern alias ModelsConsole;
using ModelMigrationCommand = ModelsConsole::PromptSpark.Recipe.Console.Commands.ModelMigrationCommand;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class ModelMigrationCommandTests
{
    [TestMethod]
    [DataRow("models")]
    [DataRow("models unknown")]
    [DataRow("models apply")]
    [DataRow("models preview --output x.json")]
    [DataRow("models rollback --database missing.db --batch invalid --operator test")]
    [DataRow("models apply --database x.db --manifest x.json")]
    [DataRow("models preview --database missing.db --output x.json --unknown no")]
    public async Task UnknownOrIncompleteCommand_ReturnsSafeArgumentExit(string command)
    {
        using var output = new StringWriter();
        (await ModelMigrationCommand.RunAsync(command.Split(' '), output)).Should().Be(2);
        output.ToString().Should().NotContain("OPENAI_API_KEY");
    }

    [TestMethod]
    public async Task PreviewApplyRollback_RunWithoutProviderAndWriteRecoverableReport()
    {
        using var f = await MigrationFixture.Create();
        var manifestPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(f.Path)!, "preview.json");
        using var output = new StringWriter();
        (await ModelMigrationCommand.RunAsync(["models", "preview", "--database", f.Path, "--output", manifestPath], output)).Should().Be(0);
        var manifest = System.Text.Json.JsonSerializer.Deserialize<PromptSpark.Domain.Models.OpenAI.ModelMigrationManifest>(
            await File.ReadAllTextAsync(manifestPath), PromptSpark.Domain.Models.OpenAI.ModelMigrationManifest.JsonOptions)!;
        f.Review(manifest);
        await File.WriteAllTextAsync(manifestPath, System.Text.Json.JsonSerializer.Serialize(manifest,
            PromptSpark.Domain.Models.OpenAI.ModelMigrationManifest.JsonOptions));
        (await ModelMigrationCommand.RunAsync(["models", "apply", "--database", f.Path, "--manifest", manifestPath, "--operator", "test"], output)).Should().Be(0);
        await using var db = f.Context();
        var batch = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(db.ModelMigrationBatches);
        (await ModelMigrationCommand.RunAsync(["models", "rollback", "--database", f.Path, "--batch", batch.BatchId.ToString(), "--operator", "test"], output)).Should().Be(0);
        output.ToString().Should().Contain(batch.BatchId.ToString()).And.NotContain("Historical prompt");
    }

    [TestMethod]
    public async Task ReportFailure_AfterCommitDoesNotDuplicateOrClaimTransactionFailed()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(f.Path)!, "reviewed.json");
        await File.WriteAllTextAsync(file, System.Text.Json.JsonSerializer.Serialize(manifest,
            PromptSpark.Domain.Models.OpenAI.ModelMigrationManifest.JsonOptions));
        var args = new[] { "models", "apply", "--database", f.Path, "--manifest", file, "--operator", "test",
            "--report", System.IO.Path.GetDirectoryName(f.Path)! };
        using var output = new StringWriter();
        (await ModelMigrationCommand.RunAsync(args, output)).Should().Be(4);
        output.ToString().Should().Contain("Committed batch").And.Contain("recover").And.NotContain("transaction failed");
        // A separate writer can acquire an immediate transaction after rendering/export failed.
        using var probe = new Microsoft.Data.Sqlite.SqliteConnection(f.ConnectionString); await probe.OpenAsync();
        using (var tx = probe.BeginTransaction(deferred: false)) tx.Commit();
        await using var db = f.Context();
        (await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.ModelMigrationBatches)).Should().Be(1);
        (await f.Service.ApplyAsync(manifest, "test")).ChangedCount.Should().Be(0);
    }

    [TestMethod]
    public async Task ReportWriter_CanAcquireIndependentWriteLockDuringRendering()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(f.Path)!, "reviewed.json");
        await File.WriteAllTextAsync(file, System.Text.Json.JsonSerializer.Serialize(manifest,
            PromptSpark.Domain.Models.OpenAI.ModelMigrationManifest.JsonOptions));
        using var writer = new LockProbeWriter(f.ConnectionString);
        (await ModelMigrationCommand.RunAsync(["models", "apply", "--database", f.Path, "--manifest", file, "--operator", "test"], writer))
            .Should().Be(0);
        writer.Acquired.Should().BeTrue();
    }

    private sealed class LockProbeWriter(string connectionString) : StringWriter
    {
        public bool Acquired { get; private set; }
        public override Task WriteLineAsync(string? value)
        {
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection(connectionString); connection.Open();
            using var transaction = connection.BeginTransaction(deferred: false); transaction.Commit(); Acquired = true;
            return base.WriteLineAsync(value);
        }
    }
}

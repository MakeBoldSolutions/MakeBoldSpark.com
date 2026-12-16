using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace WebSpark.Portal.Tests.Models;

[TestClass]
public class DefinitionModelMigrationTests
{
    [TestMethod]
    public async Task PreviewApplyRepeatRollback_PreserveHistoryAndAudit()
    {
        using var f = await MigrationFixture.Create();
        var before = await f.History();
        var manifest = await f.Service.PreviewAsync();
        manifest.Rows.Select(x => x.DefinitionId).Should().Contain(8);
        manifest.Rows.Single(x => x.DefinitionId == 9).Include.Should().BeFalse();
        manifest.Rows.Should().OnlyContain(x => x.ProposedModel == "" && x.ProposedTemperature == x.OriginalTemperature && x.ProposedWorkload == null);
        await using (var db = f.Context()) (await db.ModelMigrationBatches.CountAsync()).Should().Be(0);
        f.Review(manifest);
        var applied = await f.Service.ApplyAsync(manifest, "test-operator");
        applied.ExitCode.Should().Be(0); applied.BatchId.Should().NotBeNull(); applied.ChangedCount.Should().Be(2);
        var repeat = await f.Service.ApplyAsync(manifest, "second-operator");
        repeat.ExitCode.Should().Be(0); repeat.BatchId.Should().Be(applied.BatchId); repeat.ChangedCount.Should().Be(0);
        await using (var db = f.Context())
        {
            (await db.ModelMigrationBatches.CountAsync()).Should().Be(1);
            (await db.ModelMigrationChanges.CountAsync()).Should().Be(2);
            var eight = await db.Definitions.FindAsync(8);
            eight!.Model.Should().Be("gpt-6-luna"); eight.ReasoningEffort.Should().Be("none");
        }
        (await f.Service.RollbackAsync(applied.BatchId!.Value, "test-operator")).ExitCode.Should().Be(0);
        (await f.Service.ApplyAsync(manifest, "test-operator")).ExitCode.Should().Be(3);
        await using (var db = f.Context())
        {
            (await db.Definitions.FindAsync(8))!.Model.Should().Be("");
            (await db.ModelMigrationBatches.SingleAsync()).State.Should().Be("RolledBack");
            (await db.ModelMigrationChanges.CountAsync()).Should().Be(2);
        }
        (await f.History()).Should().Be(before);
    }

    [TestMethod]
    public async Task ReviewedPrompt_InheritsItsWorkloadModelKeepsTemperatureAndRollsBack()
    {
        using var f = await MigrationFixture.Create();
        await using (var db = f.Context())
        {
            db.Definitions.AddRange(new GPTDefinition { DefinitionId = 5, GPTName = "Wichita Pirate 4o", Model = "gpt-4o-mini", Temperature = "0.7" },
                new GPTDefinition { DefinitionId = 6, GPTName = "Same ID, different prompt", Model = "gpt-4o" });
            await db.SaveChangesAsync();
        }
        var manifest = await f.Service.PreviewAsync();
        manifest.Rows.Single(x => x.DefinitionId == 6).Include.Should().BeFalse();
        var applied = await f.Service.ApplyAsync(manifest, "test");
        applied.ExitCode.Should().Be(0); applied.ChangedCount.Should().Be(1);
        await using (var db = f.Context())
        {
            var pirate = (await db.Definitions.FindAsync(5))!;
            pirate.Model.Should().BeEmpty(); pirate.Temperature.Should().Be("0.7"); pirate.Workload.Should().Be(AiWorkload.Conversation);
        }
        (await f.Service.RollbackAsync(applied.BatchId!.Value, "test")).ExitCode.Should().Be(0);
        await using (var db = f.Context())
        {
            var pirate = (await db.Definitions.FindAsync(5))!;
            pirate.Model.Should().Be("gpt-4o-mini"); pirate.Workload.Should().BeNull();
        }
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task IncludedEditOrDelete_AbortsApplyOrRepeatWithoutMutation(bool reapply, bool delete)
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        if (reapply) (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(0);
        await f.Edit(1, delete);
        var before = await f.Store();
        (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(3);
        (await f.Store()).Should().Be(before);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task UnchangedIncludedRow_IsCheckedOnRepeatButIgnoredOnRollback(bool delete)
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var row = manifest.Rows.Single(x => x.DefinitionId == 1);
        row.ProposedModel = row.OriginalModel; row.ProposedTemperature = row.OriginalTemperature;
        row.ProposedReasoningEffort = row.OriginalReasoningEffort; manifest.RefreshHash();
        var applied = await f.Service.ApplyAsync(manifest, "test"); applied.ExitCode.Should().Be(0);
        applied.ChangedCount.Should().Be(1);
        await f.Edit(1, delete);
        var before = await f.Store();
        (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(3);
        (await f.Store()).Should().Be(before);
        (await f.Service.RollbackAsync(applied.BatchId!.Value, "test")).ExitCode.Should().Be(0);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task WhollyUnchangedManifest_CreatesNoBatchAndAlwaysRevalidates(bool delete)
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        foreach (var row in manifest.Rows)
        { row.ProposedModel = row.OriginalModel; row.ProposedTemperature = row.OriginalTemperature; row.ProposedReasoningEffort = row.OriginalReasoningEffort; }
        manifest.RefreshHash();
        var result = await f.Service.ApplyAsync(manifest, "test");
        result.ExitCode.Should().Be(0); result.BatchId.Should().BeNull();
        (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(0);
        await using (var db = f.Context())
        { (await db.ModelMigrationBatches.CountAsync()).Should().Be(0); (await db.ModelMigrationChanges.CountAsync()).Should().Be(0); }
        await f.Edit(1, delete);
        (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(3);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExcludedChanges_DoNotBlockApplyRepeatOrRollback(bool delete)
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        await f.Edit(9, delete);
        var result = await f.Service.ApplyAsync(manifest, "test"); result.ExitCode.Should().Be(0);
        (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(0);
        (await f.Service.RollbackAsync(result.BatchId!.Value, "test")).ExitCode.Should().Be(0);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RollbackConflict_IsAtomic(bool delete)
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var applied = await f.Service.ApplyAsync(manifest, "test"); await f.Edit(8, delete);
        var before = await f.Store();
        (await f.Service.RollbackAsync(applied.BatchId!.Value, "test")).ExitCode.Should().Be(3);
        (await f.Store()).Should().Be(before);
    }

    [TestMethod]
    public async Task JournalFailure_RollsBackDefinitionsAndBatch()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var before = await f.Store();
        await using (var db = f.Context())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectMigration BEFORE INSERT ON ModelMigrationBatches BEGIN SELECT RAISE(ABORT, 'Synthetic journal failure'); END;");
        (await f.Service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(4);
        (await f.Store()).Should().Be(before);
    }

    [TestMethod]
    public async Task Rollback_OwnsOnlyChangedFieldsAndPreservesOtherDefinitionContent()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync();
        foreach (var row in manifest.Rows) row.Include = row.DefinitionId == 9;
        var pin = manifest.Rows.Single(x => x.DefinitionId == 9);
        pin.ProposedReasoningEffort = "none";
        manifest.RefreshHash();
        var applied = await f.Service.ApplyAsync(manifest, "test"); applied.ExitCode.Should().Be(0);
        await using (var db = f.Context())
        {
            var journal = await db.ModelMigrationChanges.SingleAsync();
            journal.ChangedFields.Split(',').Should().BeEquivalentTo("Model", "ReasoningEffort");
            await db.Database.ExecuteSqlRawAsync("UPDATE Definitions SET Description='Unrelated retained content' WHERE DefinitionId=9");
        }
        (await f.Service.RollbackAsync(applied.BatchId!.Value, "test")).ExitCode.Should().Be(0);
        await using (var db = f.Context())
        {
            var restored = (await db.Definitions.FindAsync(9))!;
            restored.Temperature.Should().Be("0.4"); restored.Model.Should().Be("gpt-4o");
            restored.Description.Should().Be("Unrelated retained content");
        }
    }

    [TestMethod]
    public async Task CancellationWhileWaitingForLock_HasNoRetryOrMutation()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var before = await f.Store(); var attempts = 0;
        var service = new DefinitionModelMigrationService(f.Path, f.Resolver, () => { attempts++; return f.Context(); });
        using (var blocker = new SqliteConnection(f.ConnectionString))
        {
            await blocker.OpenAsync(); using var transaction = blocker.BeginTransaction(deferred: false);
            using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            Func<Task> call = async () => await Task.Run(() => service.ApplyAsync(manifest, "test", caller.Token));
            await call.Should().ThrowAsync<OperationCanceledException>();
            attempts.Should().Be(1);
        }
        (await f.Store()).Should().Be(before);
    }

    [TestMethod]
    public async Task TwoApplies_CreateExactlyOneBatch()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var results = await Task.WhenAll(Task.Run(() => f.Service.ApplyAsync(manifest, "one")),
            Task.Run(() => new DefinitionModelMigrationService(f.Path, f.Resolver).ApplyAsync(manifest, "two")));
        results.Should().OnlyContain(x => x.ExitCode == 0);
        results.Sum(x => x.ChangedCount).Should().Be(2);
        await using var db = f.Context(); (await db.ModelMigrationBatches.CountAsync()).Should().Be(1);
    }

    [TestMethod]
    public async Task EditorHoldingLock_CommitsEditBeforeApplyRevalidates()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        using var editor = new SqliteConnection(f.ConnectionString); await editor.OpenAsync();
        using var transaction = editor.BeginTransaction(deferred: false);
        using var command = editor.CreateCommand(); command.Transaction = transaction;
        command.CommandText = "UPDATE Definitions SET Temperature='0.1' WHERE DefinitionId=8"; await command.ExecuteNonQueryAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var applying = new DefinitionModelMigrationService(f.Path, f.Resolver, () => { started.TrySetResult(); return f.Context(); });
        var task = Task.Run(() => applying.ApplyAsync(manifest, "test"));
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(1200); // Force the first capped driver wait to expire; next context must reread.
        transaction.Commit();
        (await task).ExitCode.Should().Be(3);
        await using var db = f.Context(); (await db.ModelMigrationBatches.CountAsync()).Should().Be(0);
        (await db.Definitions.FindAsync(8))!.Temperature.Should().Be("0.1");
    }

    [TestMethod]
    public async Task BusyExhaustion_IsBoundedAndRecoveryUsesFreshContext()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var before = await f.Store(); var attempts = 0;
        var service = new DefinitionModelMigrationService(f.Path, f.Resolver, () => { Interlocked.Increment(ref attempts); return f.Context(); });
        using (var blocker = new SqliteConnection(f.ConnectionString))
        {
            await blocker.OpenAsync(); using var transaction = blocker.BeginTransaction(deferred: false);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            (await Task.Run(() => service.ApplyAsync(manifest, "test"))).ExitCode.Should().Be(4);
            watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(6));
            attempts.Should().Be(3);
        }
        (await f.Store()).Should().Be(before);
        (await service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(0);
    }

    [TestMethod]
    public async Task ApplyRacingRollback_RevalidatesJournalState()
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        var batch = await f.Service.ApplyAsync(manifest, "test");
        var results = await Task.WhenAll(Task.Run(() => f.Service.ApplyAsync(manifest, "repeat")),
            Task.Run(() => new DefinitionModelMigrationService(f.Path, f.Resolver).RollbackAsync(batch.BatchId!.Value, "rollback")));
        results[0].ExitCode.Should().BeOneOf(0, 3); results[1].ExitCode.Should().Be(0);
        await using var db = f.Context(); (await db.ModelMigrationBatches.SingleAsync()).State.Should().Be("RolledBack");
        (await db.Definitions.FindAsync(8))!.Model.Should().Be("");
    }

    [TestMethod]
    [DataRow("hash")]
    [DataRow("identity")]
    [DataRow("version")]
    [DataRow("settings")]
    public async Task InvalidStaticManifest_IsRejectedBeforeContextCreation(string failure)
    {
        using var f = await MigrationFixture.Create(); var manifest = await f.Service.PreviewAsync(); f.Review(manifest);
        if (failure == "hash") manifest.Hash = "bad";
        if (failure == "identity") { manifest.DatabaseIdentity = "other"; manifest.RefreshHash(); }
        if (failure == "version") { manifest.Version = 1; manifest.RefreshHash(); }
        if (failure == "settings") { manifest.Rows[0].ProposedModel = "unknown"; manifest.RefreshHash(); }
        var contexts = 0; var service = new DefinitionModelMigrationService(f.Path, f.Resolver, () => { contexts++; return f.Context(); });
        (await service.ApplyAsync(manifest, "test")).ExitCode.Should().Be(2); contexts.Should().Be(0);
    }

    private sealed class RejectJournal : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result,
            CancellationToken ct = default) => throw new IOException("Synthetic storage failure");
    }
}

internal sealed class MigrationFixture : IDisposable
{
    private readonly string _directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "webspark-migration-" + Guid.NewGuid());
    public string Path => System.IO.Path.Combine(_directory, "models.db");
    public string ConnectionString => new SqliteConnectionStringBuilder { DataSource = Path, Pooling = false, DefaultTimeout = 1 }.ToString();
    public IModelProfileResolver Resolver { get; } = new ModelProfileResolver(new ConfigurationBuilder().Build());
    public DefinitionModelMigrationService Service => new(Path, Resolver);
    public GPTDbContext Context(IInterceptor? interceptor = null)
    {
        var options = new DbContextOptionsBuilder<GPTDbContext>().UseSqlite(ConnectionString);
        if (interceptor != null) options.AddInterceptors(interceptor);
        return new GPTDbContext(options.Options);
    }
    public static async Task<MigrationFixture> Create()
    {
        var f = new MigrationFixture(); Directory.CreateDirectory(f._directory);
        await using var db = f.Context(); await db.Database.EnsureCreatedAsync();
        db.Definitions.AddRange(new GPTDefinition { DefinitionId = 1, GPTName = "Routine" },
            new GPTDefinition { DefinitionId = 8, GPTName = "Recipe" },
            new GPTDefinition { DefinitionId = 9, GPTName = "Intentional pin", Model = "gpt-4o", Temperature = "0.4" });
        var prompt = new GPTUserPrompt { UserPrompt = "Historical prompt" };
        db.Chats.Add(prompt); await db.SaveChangesAsync();
        db.DefinitionResponses.Add(new GPTDefinitionResponse { DefinitionId = 8, Definition = await db.Definitions.FindAsync(8) ?? throw new Exception(),
            Response = prompt, ResponseId = prompt.Id,
            SystemResponse = "Historical output", Model = "historical-model", TotalTokens = 99 });
        await db.SaveChangesAsync(); return f;
    }
    public void Review(ModelMigrationManifest manifest)
    {
        var routine = manifest.Rows.Single(x => x.DefinitionId == 1);
        routine.Include = true; routine.Classification = "routine"; routine.Rationale = "Operator-reviewed synthetic routine workload.";
        foreach (var row in manifest.Rows.Where(x => x.Include))
        { row.ProposedModel = "gpt-6-luna"; row.ProposedReasoningEffort = "none"; }
        manifest.RefreshHash();
    }
    public async Task Edit(int id, bool delete)
    {
        await using var db = Context(); var row = await db.Definitions.FindAsync(id);
        if (delete) db.Definitions.Remove(row!);
        else { row!.Description = "Operator edit"; row.Updated = row.Updated.AddSeconds(1); }
        await db.SaveChangesAsync();
    }
    public async Task<string> History()
    {
        await using var db = Context();
        var history = await db.DefinitionResponses.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
        return JsonSerializer.Serialize(history.Select(row =>
        {
            var values = db.Entry(row).CurrentValues;
            return values.Properties.ToDictionary(property => property.Name, property => values[property.Name]);
        }));
    }
    public async Task<string> Store()
    {
        await using var db = Context();
        return JsonSerializer.Serialize(new { Definitions = await db.Definitions.AsNoTracking().OrderBy(x => x.DefinitionId).ToListAsync(),
            Batches = await db.ModelMigrationBatches.AsNoTracking().OrderBy(x => x.CreatedUtc).ToListAsync(),
            Changes = await db.ModelMigrationChanges.AsNoTracking().OrderBy(x => x.DefinitionId).ToListAsync() });
    }
    public void Dispose() => Directory.Delete(_directory, true);
}

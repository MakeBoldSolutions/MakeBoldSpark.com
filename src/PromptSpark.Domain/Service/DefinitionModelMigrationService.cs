using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PromptSpark.Domain.Data;
using PromptSpark.Domain.Models;
using PromptSpark.Domain.Models.OpenAI;

namespace PromptSpark.Domain.Service;

public sealed class DefinitionModelMigrationService
{
    private readonly string _database;
    private readonly IModelProfileResolver _resolver;
    private readonly Func<GPTDbContext>? _createContext;
    public DefinitionModelMigrationService(string database, IModelProfileResolver resolver, Func<GPTDbContext>? createContext = null)
    {
        _database = NormalizeDatabase(database);
        _resolver = resolver; _createContext = createContext;
    }

    public static string NormalizeDatabase(string database)
    {
        if (string.IsNullOrWhiteSpace(database) || database.Contains('=') || database.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("An explicit SQLite file path is required.");
        var path = Path.GetFullPath(database);
        if (!File.Exists(path)) throw new ArgumentException("The explicit database file must exist.");
        return OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
    }

    private GPTDbContext Context(bool readOnly = false) => _createContext?.Invoke() ?? new GPTDbContext(
        new DbContextOptionsBuilder<GPTDbContext>().UseSqlite(new SqliteConnectionStringBuilder
        { DataSource = _database, Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite,
            Pooling = false, DefaultTimeout = 1 }.ToString()).Options);

    public async Task<ModelMigrationManifest> PreviewAsync(CancellationToken ct = default)
    {
        await using var db = Context(readOnly: true);
        var definitions = await db.Definitions.AsNoTracking().OrderBy(x => x.DefinitionId).ToListAsync(ct);
        var manifest = new ModelMigrationManifest { PreviewUtc = DateTimeOffset.UtcNow.ToString("O"), DatabaseIdentity = _database };
        foreach (var definition in definitions)
        {
            var pinned = !string.IsNullOrWhiteSpace(definition.Model);
            var recipe = definition.DefinitionId == ModelProfiles.RecipeDefinitionId;
            var reviewed = ReviewedWorkload(definition);
            // A blank model inherits the workload's profile. Only classifications already reviewed are included by default.
            manifest.Rows.Add(new ModelMigrationRow
            {
                DefinitionId = definition.DefinitionId, OriginalModel = definition.Model,
                OriginalTemperature = definition.Temperature, OriginalReasoningEffort = definition.ReasoningEffort,
                OriginalUpdated = definition.Updated, ProposedModel = "",
                ProposedTemperature = definition.Temperature, ProposedReasoningEffort = definition.ReasoningEffort,
                OriginalWorkload = definition.Workload, ProposedWorkload = reviewed ?? definition.Workload,
                Classification = reviewed != null ? "reviewed" : pinned ? "pinned" : recipe ? "recipe" : "unclassified",
                Rationale = reviewed != null ? "Workload reviewed 2026-12-15; inherits that profile's model." : pinned ? "Existing explicit pin; excluded pending operator review." :
                    recipe ? "Definition 8 generates recipes; operator must review." : "Workload requires operator classification; excluded.",
                Include = reviewed != null || !pinned && recipe
            });
        }
        manifest.RefreshHash();
        return manifest;
    }

    public Task<ModelMigrationResult> ApplyAsync(ModelMigrationManifest manifest, string identity, CancellationToken ct = default)
    {
        try { Validate(manifest, identity); }
        catch (ArgumentException) { return Task.FromResult(Result(2, null, manifest?.Hash, 0, [], "Invalid reviewed manifest or operator.")); }
        return WriteAsync(db => ApplyProtected(db, manifest, identity, ct), manifest.Hash, ct);
    }

    public Task<ModelMigrationResult> RollbackAsync(Guid batchId, string identity, CancellationToken ct = default)
    {
        if (batchId == Guid.Empty || string.IsNullOrWhiteSpace(identity) || identity.Length > 256)
            return Task.FromResult(Result(2, null, null, 0, [], "Invalid batch or operator."));
        return WriteAsync(db => RollbackProtected(db, batchId, identity, ct), null, ct);
    }

    private void Validate(ModelMigrationManifest manifest, string identity)
    {
        if (manifest == null || string.IsNullOrWhiteSpace(identity) || identity.Length > 256 ||
            manifest.Version != ModelMigrationManifest.CurrentVersion || manifest.DatabaseIdentity != _database || manifest.Rows == null ||
            manifest.Rows.Any(x => x == null) || manifest.Hash != manifest.ComputeHash() ||
            !DateTimeOffset.TryParse(manifest.PreviewUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var preview) ||
            preview.Offset != TimeSpan.Zero || manifest.Rows == null ||
            !manifest.Rows.Select(x => x.DefinitionId).SequenceEqual(manifest.Rows.Select(x => x.DefinitionId).Distinct().Order()) ||
            manifest.Rows.Any(x => x.DefinitionId <= 0))
            throw new ArgumentException("Invalid manifest.");
        foreach (var row in manifest.Rows.Where(x => x.Include))
        {
            if (row.Classification is not ("routine" or "demanding" or "recipe" or "pinned" or "unclassified" or "reviewed") ||
                string.IsNullOrWhiteSpace(row.Rationale) || row.OriginalModel == null || row.OriginalTemperature == null ||
                row.ProposedModel == null || row.ProposedTemperature == null ||
                row.ProposedWorkload is { } workload && !Enum.IsDefined(workload))
                throw new ArgumentException("Invalid reviewed row.");
            var proposed = new DefinitionDto { DefinitionId = row.DefinitionId, Model = row.ProposedModel, Workload = row.ProposedWorkload,
                Temperature = row.ProposedTemperature, ReasoningEffort = row.ProposedReasoningEffort };
            var settings = _resolver.Resolve(row.Classification == "recipe" ? ModelProfiles.RecipeGeneration
                : DefinitionModelCheck.ProfileFor(proposed), proposed);
            if ((row.DefinitionId == ModelProfiles.RecipeDefinitionId || row.Classification == "recipe") && !settings.SupportsStrictSchema)
                throw new ArgumentException("Recipe model lacks schema support.");
        }
    }

    private async Task<ModelMigrationResult> WriteAsync(Func<GPTDbContext, Task<ModelMigrationResult>> operation,
        string? hash, CancellationToken ct)
    {
        var wait = Stopwatch.StartNew();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var commitStarted = false;
            try
            {
                ct.ThrowIfCancellationRequested();
                await using var db = Context();
                db.Database.SetCommandTimeout(1);
                await db.Database.OpenConnectionAsync(ct);
                var connection = (SqliteConnection)db.Database.GetDbConnection();
                connection.DefaultTimeout = 1;
                using var transaction = connection.BeginTransaction(deferred: false);
                await using var enlisted = await db.Database.UseTransactionAsync(transaction, ct);
                var result = await operation(db);
                if (result.ExitCode != 0) return result;
                ct.ThrowIfCancellationRequested();
                if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync(ct);
                ct.ThrowIfCancellationRequested();
                // A commit exception can have an ambiguous outcome: never retry it.
                commitStarted = true;
                await transaction.CommitAsync(ct);
                return result;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception error) when (!commitStarted && Busy(error))
            {
                if (attempt == 2 || wait.Elapsed >= TimeSpan.FromSeconds(5))
                    return Result(4, null, hash, 0, [], "SQLite lock wait exhausted; no batch committed.");
                var remaining = TimeSpan.FromSeconds(5) - wait.Elapsed;
                await Task.Delay(remaining < TimeSpan.FromMilliseconds(100) ? remaining : TimeSpan.FromMilliseconds(100), ct);
            }
            catch (Exception)
            { return Result(4, null, hash, 0, [], commitStarted ? "Commit outcome uncertain; inspect journal before recovery." : "Storage failure; no batch committed."); }
        }
        return Result(4, null, hash, 0, [], "SQLite lock wait exhausted.");
    }

    private static bool Busy(Exception error) => error is SqliteException { SqliteErrorCode: 5 or 6 } ||
        error is DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 5 or 6 } };

    private static async Task<ModelMigrationResult> ApplyProtected(GPTDbContext db, ModelMigrationManifest manifest,
        string identity, CancellationToken ct)
    {
        var batch = await db.ModelMigrationBatches.Include(x => x.Changes).SingleOrDefaultAsync(x => x.ManifestHash == manifest.Hash, ct);
        if (batch != null && (batch.State != "Applied" || batch.DatabaseIdentity != manifest.DatabaseIdentity || batch.ManifestVersion != manifest.Version))
            return Result(3, batch.BatchId, manifest.Hash, 0, [], "Manifest was rolled back or does not match its journal; create a new preview.");
        var included = manifest.Rows.Where(x => x.Include).ToList();
        var ids = included.Select(x => x.DefinitionId).ToList();
        var definitions = await db.Definitions.Where(x => ids.Contains(x.DefinitionId)).ToDictionaryAsync(x => x.DefinitionId, ct);
        var conflicts = new List<int>();
        foreach (var row in included)
        {
            var change = batch?.Changes.SingleOrDefault(x => x.DefinitionId == row.DefinitionId);
            if (!definitions.TryGetValue(row.DefinitionId, out var current) ||
                !(change == null ? Matches(current, row.OriginalModel, row.OriginalTemperature, row.OriginalReasoningEffort, row.OriginalWorkload, row.OriginalUpdated) :
                    Matches(current, change.NewModel, change.NewTemperature, change.NewReasoningEffort, change.NewWorkload, change.AfterUpdated)))
                conflicts.Add(row.DefinitionId);
        }
        if (conflicts.Count != 0) return Result(3, batch?.BatchId, manifest.Hash, 0, conflicts, "Included definitions changed; preview and review again.");
        if (batch != null) return Result(0, batch.BatchId, manifest.Hash, 0, [], "Applied manifest verified; no changes.");
        var changed = included.Where(x => Fields(x).Count != 0).ToList();
        if (changed.Count == 0) return Result(0, null, manifest.Hash, 0, [], "No changed fields; no batch created or available to roll back.");
        var now = DateTime.UtcNow;
        batch = new ModelMigrationBatch { BatchId = Guid.NewGuid(), ManifestVersion = manifest.Version, ManifestHash = manifest.Hash,
            DatabaseIdentity = manifest.DatabaseIdentity, CreatedUtc = now, AppliedUtc = now, Operator = identity };
        foreach (var row in changed)
        {
            var current = definitions[row.DefinitionId];
            var fields = Fields(row);
            batch.Changes.Add(new ModelMigrationChange
            {
                DefinitionId = row.DefinitionId, OldModel = row.OriginalModel, NewModel = row.ProposedModel,
                OldTemperature = row.OriginalTemperature, NewTemperature = row.ProposedTemperature,
                OldReasoningEffort = row.OriginalReasoningEffort, NewReasoningEffort = row.ProposedReasoningEffort,
                OldWorkload = row.OriginalWorkload, NewWorkload = row.ProposedWorkload,
                ChangedFields = string.Join(",", fields), BeforeUpdated = row.OriginalUpdated, AfterUpdated = now,
                Classification = row.Classification, Rationale = row.Rationale
            });
            if (fields.Contains("Model")) current.Model = row.ProposedModel;
            if (fields.Contains("Temperature")) current.Temperature = row.ProposedTemperature;
            if (fields.Contains("ReasoningEffort")) current.ReasoningEffort = row.ProposedReasoningEffort;
            if (fields.Contains("Workload")) current.Workload = row.ProposedWorkload;
            current.Updated = now;
        }
        db.ModelMigrationBatches.Add(batch);
        return Result(0, batch.BatchId, manifest.Hash, changed.Count, [], "Batch applied atomically.");
    }

    private async Task<ModelMigrationResult> RollbackProtected(GPTDbContext db, Guid id, string identity, CancellationToken ct)
    {
        var batch = await db.ModelMigrationBatches.Include(x => x.Changes).SingleOrDefaultAsync(x => x.BatchId == id, ct);
        if (batch == null || batch.DatabaseIdentity != _database) return Result(3, id, null, 0, [], "Batch not found for this database.");
        if (batch.State == "RolledBack") return Result(0, id, batch.ManifestHash, 0, [], "Batch already rolled back.");
        if (batch.State != "Applied") return Result(3, id, batch.ManifestHash, 0, [], "Invalid journal state.");
        var ids = batch.Changes.Select(x => x.DefinitionId).ToList();
        var definitions = await db.Definitions.Where(x => ids.Contains(x.DefinitionId)).ToDictionaryAsync(x => x.DefinitionId, ct);
        var conflicts = batch.Changes.Where(x => !definitions.TryGetValue(x.DefinitionId, out var current) ||
            !Matches(current, x.NewModel, x.NewTemperature, x.NewReasoningEffort, x.NewWorkload, x.AfterUpdated)).Select(x => x.DefinitionId).ToList();
        if (conflicts.Count != 0) return Result(3, id, batch.ManifestHash, 0, conflicts, "Rollback targets changed; nothing restored.");
        foreach (var change in batch.Changes)
        {
            var current = definitions[change.DefinitionId];
            var fields = change.ChangedFields.Split(',');
            if (fields.Contains("Model")) current.Model = change.OldModel;
            if (fields.Contains("Temperature")) current.Temperature = change.OldTemperature;
            if (fields.Contains("ReasoningEffort")) current.ReasoningEffort = change.OldReasoningEffort;
            if (fields.Contains("Workload")) current.Workload = change.OldWorkload;
            current.Updated = change.BeforeUpdated;
        }
        batch.State = "RolledBack"; batch.RolledBackUtc = DateTime.UtcNow; batch.RollbackOperator = identity;
        return Result(0, id, batch.ManifestHash, batch.Changes.Count, [], "Journal-owned settings restored atomically.");
    }

    private static List<string> Fields(ModelMigrationRow row)
    {
        var fields = new List<string>();
        if (row.OriginalModel != row.ProposedModel) fields.Add("Model");
        if (row.OriginalTemperature != row.ProposedTemperature) fields.Add("Temperature");
        if (row.OriginalReasoningEffort != row.ProposedReasoningEffort) fields.Add("ReasoningEffort");
        if (row.OriginalWorkload != row.ProposedWorkload) fields.Add("Workload");
        return fields;
    }
    // Classifications the owner reviewed. The name must match too, so a different store's IDs are never misread.
    private static readonly IReadOnlyDictionary<int, (string Name, AiWorkload Workload)> Reviewed =
        new Dictionary<int, (string, AiWorkload)>
        {
            [1] = ("Wichita Wisdom 3.5", AiWorkload.Conversation), [2] = ("ICT Sarcasm 3.5", AiWorkload.Conversation),
            [3] = ("Wichita Wisdom 4o", AiWorkload.Conversation), [4] = ("ICT Sarcasm 4o", AiWorkload.Conversation),
            [5] = ("Wichita Pirate 4o", AiWorkload.Conversation), [6] = ("Glam Guru 4o", AiWorkload.Conversation),
            [7] = ("Corporate Couture 4o", AiWorkload.Conversation), [8] = ("MOM Recipe", AiWorkload.Task),
            [9] = ("IVR Response", AiWorkload.Task), [10] = ("CRUD Code Partner 4o", AiWorkload.Task),
            [11] = ("VB to C# GPT", AiWorkload.Task), [12] = ("C# Challenge Assistant 4o", AiWorkload.Interactive),
            [13] = ("MarkHazleton.com", AiWorkload.Task), [14] = ("Boho Chic Whisperer 4o", AiWorkload.Conversation),
            [15] = ("Alex English Tutor", AiWorkload.Conversation), [16] = ("Alex 2.0", AiWorkload.Conversation),
            [17] = ("Alex 3.0", AiWorkload.Conversation), [18] = ("Residential Property Listings", AiWorkload.Task),
            [19] = ("Luxury Property Listings", AiWorkload.Task), [20] = ("Wine Dinner Planner", AiWorkload.Interactive),
            [21] = ("Succession Planner", AiWorkload.Interactive), [22] = ("Keller Texas Helpful", AiWorkload.Interactive),
            [23] = ("Keller Y'all", AiWorkload.Conversation), [24] = ("Timeless Elegance Expert", AiWorkload.Conversation),
            [25] = ("AzureDevOpsWiki", AiWorkload.Task), [26] = ("Joke Explainer", AiWorkload.Task),
            [27] = ("Art Historian", AiWorkload.Interactive), [28] = ("GitHub ReadMe", AiWorkload.Task),
            [29] = ("PromptSpark.Chat Workflow", AiWorkload.Task), [30] = ("Law And Order Classic Cast", AiWorkload.Task),
            [31] = ("Barley", AiWorkload.Conversation), [32] = ("JSON Documenter", AiWorkload.Task),
            [33] = ("Deserted Island Chat", AiWorkload.Conversation), [34] = ("Obituary Writer", AiWorkload.Task),
            [35] = ("ShareSmallBizChat", AiWorkload.Interactive),
            [36] = ("Professional Revenue Recognition Letter Generator", AiWorkload.Task),
            [37] = ("Management Discussion & Analysis", AiWorkload.Interactive)
        };
    private static AiWorkload? ReviewedWorkload(GPTDefinition definition) =>
        Reviewed.TryGetValue(definition.DefinitionId, out var entry) && entry.Name == definition.GPTName.Trim() ? entry.Workload : null;

    private static bool Matches(GPTDefinition row, string model, string temperature, string? reasoning, AiWorkload? workload, DateTime updated) =>
        row.Model == model && row.Temperature == temperature && row.ReasoningEffort == reasoning && row.Workload == workload && row.Updated == updated;
    private static ModelMigrationResult Result(int code, Guid? batch, string? hash, int count, IReadOnlyList<int> ids, string message) =>
        new(code, batch, hash, count, ids, message);
}

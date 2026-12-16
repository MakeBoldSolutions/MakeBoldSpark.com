using System.Text.Json;
using Microsoft.Extensions.Configuration;
using PromptSpark.Domain.Models.OpenAI;
using PromptSpark.Domain.Service;

namespace PromptSpark.Recipe.Console.Commands;

public static class ModelMigrationCommand
{
    private const string Usage = "Usage: models preview --database <existing.db> --output <manifest.json> | models apply --database <existing.db> --manifest <reviewed.json> --operator <identity> [--report <report.json>] | models rollback --database <existing.db> --batch <uuid> --operator <identity> [--report <report.json>]";
    public static async Task<int> RunAsync(string[] args, TextWriter output, CancellationToken ct = default)
    {
        try
        {
            if (args.Length < 2 || args[0] != "models" || args[1] is not ("preview" or "apply" or "rollback"))
            { await output.WriteLineAsync(Usage); return 2; }
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            var allowed = args[1] switch
            { "preview" => new[] { "--database", "--output" }, "apply" => ["--database", "--manifest", "--operator", "--report"],
                _ => ["--database", "--batch", "--operator", "--report"] };
            for (var i = 2; i < args.Length; i += 2)
            {
                if (i + 1 >= args.Length || !allowed.Contains(args[i]) || string.IsNullOrWhiteSpace(args[i + 1]) ||
                    args[i + 1].StartsWith("--", StringComparison.Ordinal) || !values.TryAdd(args[i], args[i + 1]))
                    throw new ArgumentException("Invalid arguments.");
            }
            var required = args[1] == "preview" ? new[] { "--database", "--output" } :
                args[1] == "apply" ? ["--database", "--manifest", "--operator"] : ["--database", "--batch", "--operator"];
            if (required.Any(x => !values.ContainsKey(x))) throw new ArgumentException("Missing arguments.");
            var database = DefinitionModelMigrationService.NormalizeDatabase(values["--database"]);
            foreach (var pathKey in new[] { "--output", "--report" })
                if (values.TryGetValue(pathKey, out var target) &&
                    (Path.GetFullPath(target).Equals(database, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) ||
                        values.TryGetValue("--manifest", out var source) && Path.GetFullPath(target).Equals(Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Output must not overwrite the database or reviewed manifest.");
            var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
            var service = new DefinitionModelMigrationService(database, new ModelProfileResolver(configuration));
            if (args[1] == "preview")
            {
                var manifest = await service.PreviewAsync(ct);
                await File.WriteAllTextAsync(values["--output"], JsonSerializer.Serialize(manifest, ModelMigrationManifest.JsonOptions), ct);
                await output.WriteLineAsync($"Read-only preview {manifest.Hash}: {manifest.Rows.Count} rows; review classifications and inclusion before apply.");
                return 0;
            }
            ModelMigrationResult result;
            if (args[1] == "apply")
            {
                var manifest = JsonSerializer.Deserialize<ModelMigrationManifest>(await File.ReadAllTextAsync(values["--manifest"], ct),
                    ModelMigrationManifest.JsonOptions) ?? throw new ArgumentException("Missing manifest.");
                result = await service.ApplyAsync(manifest, values["--operator"], ct);
            }
            else
            {
                if (!Guid.TryParse(values["--batch"], out var id)) throw new ArgumentException("Invalid batch.");
                result = await service.RollbackAsync(id, values["--operator"], ct);
            }
            // The service has already disposed its transaction and context before report rendering/export.
            var report = JsonSerializer.Serialize(result, ModelMigrationManifest.JsonOptions);
            await output.WriteLineAsync(report);
            if (values.TryGetValue("--report", out var file))
            {
                try { await File.WriteAllTextAsync(file, report, ct); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    await output.WriteLineAsync(result.ExitCode == 0 && result.BatchId.HasValue
                        ? $"Committed batch {result.BatchId}; report export failed. Inspect the journal and recover the report by repeating the reviewed command."
                        : "Report export failed; inspect the command result above.");
                    return 4;
                }
            }
            return result.ExitCode;
        }
        catch (Exception error) when (error is ArgumentException or JsonException)
        { await output.WriteLineAsync("Invalid command, database identity or manifest. " + Usage); return 2; }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        { await output.WriteLineAsync("Storage operation failed. Inspect the database journal before recovery."); return 4; }
    }
}

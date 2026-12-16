using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PromptSpark.Domain.Models.OpenAI;

public sealed class ModelMigrationManifest
{
    public const int CurrentVersion = 2;
    public int Version { get; set; } = CurrentVersion;
    public string PreviewUtc { get; set; } = "";
    public string DatabaseIdentity { get; set; } = "";
    public string Hash { get; set; } = "";
    public List<ModelMigrationRow> Rows { get; set; } = [];
    public static JsonSerializerOptions JsonOptions { get; } = new()
    { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, WriteIndented = true };

    public void RefreshHash() => Hash = ComputeHash();
    public string ComputeHash()
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(new { Version, PreviewUtc, DatabaseIdentity, Rows }, JsonOptions));
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            Canonical(writer, document.RootElement);
        return Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
    }
    private static void Canonical(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal))
            { writer.WritePropertyName(property.Name); Canonical(writer, property.Value); }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        { writer.WriteStartArray(); foreach (var item in value.EnumerateArray()) Canonical(writer, item); writer.WriteEndArray(); }
        else value.WriteTo(writer);
    }
}

public sealed class ModelMigrationRow
{
    public int DefinitionId { get; set; }
    public string OriginalModel { get; set; } = "";
    public string OriginalTemperature { get; set; } = "";
    public string? OriginalReasoningEffort { get; set; }
    public AiWorkload? OriginalWorkload { get; set; }
    public DateTime OriginalUpdated { get; set; }
    public string ProposedModel { get; set; } = "";
    public string ProposedTemperature { get; set; } = "";
    public string? ProposedReasoningEffort { get; set; }
    public AiWorkload? ProposedWorkload { get; set; }
    public string Classification { get; set; } = "";
    public string Rationale { get; set; } = "";
    public bool Include { get; set; }
}

public sealed record ModelMigrationResult(int ExitCode, Guid? BatchId, string? ManifestHash, int ChangedCount,
    IReadOnlyList<int> ConflictIds, string Message);

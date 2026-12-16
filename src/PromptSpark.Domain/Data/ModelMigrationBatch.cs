namespace PromptSpark.Domain.Data;

public sealed class ModelMigrationBatch
{
    public Guid BatchId { get; set; }
    public int ManifestVersion { get; set; }
    public string ManifestHash { get; set; } = "";
    public string DatabaseIdentity { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime AppliedUtc { get; set; }
    public DateTime? RolledBackUtc { get; set; }
    public string Operator { get; set; } = "";
    public string? RollbackOperator { get; set; }
    public string State { get; set; } = "Applied";
    public List<ModelMigrationChange> Changes { get; set; } = [];
}

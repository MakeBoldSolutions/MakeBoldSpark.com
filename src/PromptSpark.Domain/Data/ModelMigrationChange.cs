using PromptSpark.Domain.Models;

namespace PromptSpark.Domain.Data;

public sealed class ModelMigrationChange
{
    public Guid BatchId { get; set; }
    public int DefinitionId { get; set; }
    public ModelMigrationBatch Batch { get; set; } = null!;
    public string OldModel { get; set; } = "";
    public string NewModel { get; set; } = "";
    public string OldTemperature { get; set; } = "";
    public string NewTemperature { get; set; } = "";
    public string? OldReasoningEffort { get; set; }
    public string? NewReasoningEffort { get; set; }
    public AiWorkload? OldWorkload { get; set; }
    public AiWorkload? NewWorkload { get; set; }
    public string ChangedFields { get; set; } = "";
    public DateTime BeforeUpdated { get; set; }
    public DateTime AfterUpdated { get; set; }
    public string Classification { get; set; } = "";
    public string Rationale { get; set; } = "";
}

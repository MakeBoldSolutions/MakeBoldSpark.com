using PromptSpark.Domain.Models;
using System.ComponentModel.DataAnnotations;

namespace PromptSpark.Domain.Data;

public class GPTDefinitionType
{
    [Key]
    public string DefinitionType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public OutputType OutputType { get; set; }
    public DateTime Created { get; set; } = DateTime.Now;
    public DateTime Updated { get; set; } = DateTime.Now;
}

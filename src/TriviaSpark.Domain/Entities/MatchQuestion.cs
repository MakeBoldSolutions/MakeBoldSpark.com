namespace TriviaSpark.Domain.Entities;

public class MatchQuestion : BaseEntity
{
    public string QuestionId { get; set; } = string.Empty;
    public int MatchId { get; set; }
    public virtual Question Question { get; set; } = null!;
    public virtual Match Match { get; set; } = null!;

}


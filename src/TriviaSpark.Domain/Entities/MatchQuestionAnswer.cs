namespace TriviaSpark.Domain.Entities;

public class MatchQuestionAnswer : BaseEntity
{
    public MatchQuestionAnswer()
    {

    }
    public string QuestionId { get; set; } = string.Empty;
    public int AnswerId { get; set; }
    public int MatchId { get; set; }
    public virtual Match Match { get; set; } = null!;
    public virtual Question Question { get; set; } = null!;
    public virtual QuestionAnswer Answer { get; set; } = null!;
    public string? Comment { get; set; }
    public int ElapsedTime { get; set; }
}


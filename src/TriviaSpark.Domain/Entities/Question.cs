using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TriviaSpark.Domain.Entities;

public class Question : BaseEntity
{
    [Key]
    public string QuestionId { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public Models.Difficulty Difficulty { get; set; }
    public Models.QuestionType Type { get; set; }
    public string Source { get; set; } = string.Empty;
    public virtual ICollection<MatchQuestion> MatchQuestions { get; set; } = [];
    public virtual ICollection<MatchQuestionAnswer> MatchQuestionAnswers { get; set; } = [];
    public virtual ICollection<QuestionAnswer> Answers { get; set; } = [];

    [NotMapped]
    public string? CorrectAnswer
    {
        get
        {
            Answers ??= [];

            return Answers.Where(w => w.IsCorrect == true).Select(s => s.AnswerText).FirstOrDefault();
        }
    }

    [NotMapped]
    public List<string> IncorrectAnswers
    {
        get
        {
            Answers ??= [];

            return [.. Answers.Where(w => w.IsCorrect == false).Select(s => s.AnswerText)];
        }
    }
}


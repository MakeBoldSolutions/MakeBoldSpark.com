namespace TriviaSpark.Domain.OpenTriviaDb;

public class Trivia
{
    public required string category { get; set; }
    public required string type { get; set; }
    public required string difficulty { get; set; }
    public required string question { get; set; }
    public required string correct_answer { get; set; }
    public required string[] incorrect_answers { get; set; }
}

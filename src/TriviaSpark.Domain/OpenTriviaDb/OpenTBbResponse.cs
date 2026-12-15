namespace TriviaSpark.Domain.OpenTriviaDb;

public class OpenTBbResponse
{
    public int response_code { get; set; }
    public required Trivia[] results { get; set; }
}

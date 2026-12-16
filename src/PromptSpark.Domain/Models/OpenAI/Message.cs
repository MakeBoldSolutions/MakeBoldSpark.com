namespace PromptSpark.Domain.Models.OpenAI
{
    public class Message
    {
        public string role { get; set; } = string.Empty;
        public string content { get; set; } = string.Empty;
        public string? refusal { get; set; }
    }
}

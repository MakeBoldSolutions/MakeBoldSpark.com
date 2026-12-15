namespace TriviaSpark.Domain.Entities;

// Add profile data for application users by adding properties to the TriviaSparkWebUser class
public class TriviaSparkWebUser
{
    public string UserName { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public byte[]? ProfilePicture { get; set; }
    public virtual ICollection<Match> Matches { get; set; } = [];
}

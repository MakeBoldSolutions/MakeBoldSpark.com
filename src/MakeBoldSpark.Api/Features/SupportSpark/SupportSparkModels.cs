using System.Text.Json.Serialization;

namespace MakeBoldSpark.Api.Features.SupportSpark;

public record AccountRequest(string? Email, string? Password, string? FirstName, string? LastName, bool AcceptPrivacy);
public record SignInRequest(string? Email, string? Password);
public record PasswordResetRequest(string? Email, string? Code, string? NewPassword);
public record PasswordChangeRequest(string? CurrentPassword, string? NewPassword);
public record AccountDeletionRequest(string? Password);
public record ConversationWrite(string? Title, string? InitialMessage, Guid[]? ImageIds);
public record MessageWrite(string? Content, Guid[]? ImageIds);
public record ReportWrite(string? Reason);
public record InvitationWrite(string? Email);
public record InvitationAnswer(string? Status);
public record ReportResolution(bool RemoveMessage);

public record SupportSparkNotice(string Message);
public record MemberResponse(Guid Id, string Email, string FirstName, string? LastName, DateTime CreatedAt);
public record ConversationResponse(int Id, Guid MemberId, string MemberName, string Title, DateTime CreatedAt, ConversationData Data);
public record ConversationData(IReadOnlyList<MessageResponse> Messages);
public record MessageResponse(Guid Id, Guid AuthorId, string AuthorName, string Content, DateTime Timestamp, IReadOnlyList<string> Images);
public record ImageResponse(Guid Id, string Url);
public record SupporterResponse(int Id, Guid MemberId, string SupporterId, string Status, DateTime CreatedAt)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? SupporterName { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? SupporterEmail { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? MemberName { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? MemberEmail { get; init; }
}
public record SupporterLists(IReadOnlyList<SupporterResponse> MySupporters, IReadOnlyList<SupporterResponse> Supporting);
public record AccountResponse(Guid Id, string Email, string Name, string Status, DateTime CreatedAt);
public record ResetCodeResponse(string Code, DateTime ExpiresAt);
public record ReportResponse(int Id, string ReporterName, Guid AuthorId, string AuthorName, string Text, int Pictures, string Reason, DateTime CreatedAt);

/// <summary>A request that is refused for an expected reason; the message is shown to the person.</summary>
public sealed class SupportSparkRefusal(int status, string message) : Exception(message)
{
    public int Status { get; } = status;

    public static SupportSparkRefusal Invalid(string message) => new(StatusCodes.Status400BadRequest, message);
    public static SupportSparkRefusal NotFound() => new(StatusCodes.Status404NotFound, "Not found.");
    public static SupportSparkRefusal Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}

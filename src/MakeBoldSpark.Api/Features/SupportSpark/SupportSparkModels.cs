using System.Text.Json.Serialization;

namespace MakeBoldSpark.Api.Features.SupportSpark;

public record ConversationWrite(string? Title, string? InitialMessage, Guid[]? ImageIds);
public record MessageWrite(string? Content, Guid[]? ImageIds);
public record ReportWrite(string? Reason);
public record InvitationWrite(string? Email);
public record InvitationAnswer(string? Status);
public record ReportResolution(bool RemoveMessage);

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
public record ReportResponse(int Id, string ReporterName, Guid AuthorId, string AuthorName, string Text, int Pictures, string Reason, DateTime CreatedAt);

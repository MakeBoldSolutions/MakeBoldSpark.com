namespace MakeBoldSpark.Api.Features.Members;

public record AccountRequest(string? Email, string? Password, string? FirstName, string? LastName, bool AcceptPrivacy);
public record SignInRequest(string? Email, string? Password);
public record PasswordResetRequest(string? Email, string? Code, string? NewPassword);
public record PasswordChangeRequest(string? CurrentPassword, string? NewPassword);
public record AccountDeletionRequest(string? Password);

public record MemberNotice(string Message);
public record MemberResponse(Guid Id, string Email, string FirstName, string? LastName, DateTime CreatedAt);
public record AccountResponse(Guid Id, string Email, string Name, string Status, DateTime CreatedAt);
public record ResetCodeResponse(string Code, DateTime ExpiresAt);

/// <summary>A request that is refused for an expected reason; the message is shown to the person.</summary>
public sealed class MemberRefusal(int status, string message) : Exception(message)
{
    public int Status { get; } = status;

    public static MemberRefusal Invalid(string message) => new(StatusCodes.Status400BadRequest, message);
    public static MemberRefusal NotFound() => new(StatusCodes.Status404NotFound, "Not found.");
    public static MemberRefusal Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}

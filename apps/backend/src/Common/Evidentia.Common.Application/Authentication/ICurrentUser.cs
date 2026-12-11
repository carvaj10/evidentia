namespace Evidentia.Common.Application.Authentication;

// The signed-in user of the current HTTP request (session cookie issued by the Identity module).
// Handlers inject it instead of receiving the user id in the command, so a client can never act
// on behalf of someone else. Outside a request (background messages) there is no user:
// UserId/Email throw InvalidOperationException, which Wolverine treats as a non-retryable bug.
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid UserId { get; }

    // Normalized (trimmed, lower case) - compare it with EmailAddress.Normalize(...) values.
    string Email { get; }

    // Evidentia team (Identity:TeamEmails): sees statistics, not other people's cases.
    bool IsTeamMember { get; }
}

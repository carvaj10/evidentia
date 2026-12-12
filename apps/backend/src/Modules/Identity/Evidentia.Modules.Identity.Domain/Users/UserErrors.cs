using Evidentia.Common.Domain;

namespace Evidentia.Modules.Identity.Domain.Users;

public static class UserErrors
{
    public static readonly Error InvalidGoogleToken = Error.Unauthorized("Identity.InvalidGoogleToken");

    public static readonly Error EmailNotVerified = Error.Unauthorized("Identity.EmailNotVerified");

    public static readonly Error GoogleSignInNotConfigured = Error.Failure("Identity.GoogleSignInNotConfigured");

    public static readonly Error GoogleUnavailable = Error.Failure("Identity.GoogleUnavailable");

    public static Error NotFound(Guid userId) => Error.NotFound("Identity.UserNotFound", new { userId });
}

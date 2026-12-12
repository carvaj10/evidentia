namespace Evidentia.Common.Application.Authentication;

// Role claim values. The role is never stored in the session cookie: it is resolved on every
// request from Identity:TeamEmails, so removing someone from the team takes effect at once.
public static class Roles
{
    public const string Team = "team";
    public const string Client = "client";
}

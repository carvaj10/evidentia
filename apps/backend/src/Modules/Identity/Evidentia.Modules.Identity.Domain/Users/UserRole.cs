namespace Evidentia.Modules.Identity.Domain.Users;

// Role recorded at the last sign-in (for statistics). Authorization does not read it: the
// effective role is resolved on every request from Identity:TeamEmails.
public enum UserRole
{
    Client,
    Team,
}

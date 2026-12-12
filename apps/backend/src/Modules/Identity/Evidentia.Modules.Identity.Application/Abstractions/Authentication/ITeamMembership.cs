namespace Evidentia.Modules.Identity.Application.Abstractions.Authentication;

// Who belongs to the Evidentia team: the emails in Identity:TeamEmails.
public interface ITeamMembership
{
    bool IsTeamMember(string? email);
}

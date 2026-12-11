using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Domain.Cases;

// A person invited to a case, by email. Created only through Case.Invite.
public sealed class CaseMember : Entity
{
    private CaseMember()
    {
    }

    public Guid CaseId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public Guid InvitedBy { get; private set; }

    public DateTime InvitedAt { get; private set; }

    internal static CaseMember Create(Guid caseId, string normalizedEmail, Guid invitedBy, DateTime utcNow)
    {
        return new CaseMember
        {
            CaseId = caseId,
            Email = normalizedEmail,
            InvitedBy = invitedBy,
            InvitedAt = utcNow,
        };
    }
}

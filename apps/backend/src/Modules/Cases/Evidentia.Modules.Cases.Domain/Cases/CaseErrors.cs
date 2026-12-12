using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Domain.Cases;

public static class CaseErrors
{
    // Also returned when the case exists but the user can't see it: never reveal that it exists.
    public static Error NotFound(Guid caseId) => Error.NotFound("Cases.NotFound", new { caseId });

    public static readonly Error OnlyOwnerCanInvite = Error.Forbidden("Cases.OnlyOwnerCanInvite");

    public static readonly Error OnlyOwnerCanEdit = Error.Forbidden("Cases.OnlyOwnerCanEdit");

    public static readonly Error CannotInviteOwner = Error.Problem("Cases.CannotInviteOwner");

    public static Error AlreadyMember(string email) => Error.Conflict("Cases.AlreadyMember", new { email });

    public static Error MemberLimitReached(int max) => Error.Problem("Cases.MemberLimitReached", new { max });
}

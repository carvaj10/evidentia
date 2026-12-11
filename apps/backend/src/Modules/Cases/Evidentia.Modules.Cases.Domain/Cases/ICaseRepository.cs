namespace Evidentia.Modules.Cases.Domain.Cases;

public interface ICaseRepository
{
    // Loads the case with its members (needed to invite, to edit and to check access).
    Task<Case?> GetWithMembersAsync(Guid caseId, CancellationToken cancellationToken = default);

    void Insert(Case @case);

    void AddMember(CaseMember member);
}

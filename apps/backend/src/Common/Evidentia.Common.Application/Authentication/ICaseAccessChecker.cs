namespace Evidentia.Common.Application.Authentication;

// Whether a user may see a case: they own it or were invited to it by email. Implemented by the
// Cases module (owner of that data) and used by anything outside it that is scoped to a case:
// the SignalR hub (JoinCase) and, later, Evidences/Analyses/Reports before touching a case.
public interface ICaseAccessChecker
{
    Task<bool> CanAccessAsync(Guid caseId, Guid userId, string email, CancellationToken cancellationToken = default);
}

namespace Evidentia.Modules.Cases.PublicApi;

// Synchronous reads other modules may do on Cases. Implemented in Cases.Infrastructure.
public interface ICasesApi
{
    // The case as case.schema.json describes it, or null if it does not exist. No access check:
    // callers check access first (ICaseAccessChecker) or run in the background for a case that
    // was already checked.
    Task<CaseSnapshot?> GetAsync(Guid caseId, CancellationToken cancellationToken = default);
}

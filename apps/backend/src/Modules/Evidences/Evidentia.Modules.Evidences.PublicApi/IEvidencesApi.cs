namespace Evidentia.Modules.Evidences.PublicApi;

// Synchronous reads other modules may do on Evidences. Implemented in Evidences.Infrastructure.
public interface IEvidencesApi
{
    // The processed evidences of the case, oldest first, each with its text by page (what the
    // analyses read and cite). No access check: see ICasesApi.GetAsync.
    Task<IReadOnlyList<ProcessedEvidence>> GetProcessedAsync(Guid caseId, CancellationToken cancellationToken = default);

    // How many evidences of the case are processed, without loading their text.
    Task<int> CountProcessedAsync(Guid caseId, CancellationToken cancellationToken = default);
}

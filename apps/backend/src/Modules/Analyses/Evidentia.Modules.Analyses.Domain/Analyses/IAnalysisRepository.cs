namespace Evidentia.Modules.Analyses.Domain.Analyses;

public interface IAnalysisRepository
{
    // The evidences of the case that already have a document analysis: a new run skips them.
    Task<IReadOnlyCollection<Guid>> GetAnalyzedEvidenceIdsAsync(Guid caseId, CancellationToken cancellationToken = default);

    // The case analyses not yet stale, to mark them when the case changes.
    Task<IReadOnlyList<Analysis>> GetCurrentCaseAnalysesAsync(Guid caseId, CancellationToken cancellationToken = default);

    // The analysis of that evidence (scope document), if it has one.
    Task<Analysis?> GetDocumentAnalysisAsync(Guid evidenceId, CancellationToken cancellationToken = default);

    void Insert(Analysis analysis);

    void Remove(Analysis analysis);
}

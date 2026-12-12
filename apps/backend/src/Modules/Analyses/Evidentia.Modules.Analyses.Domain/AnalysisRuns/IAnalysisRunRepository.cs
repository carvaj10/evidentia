namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

public interface IAnalysisRunRepository
{
    Task<AnalysisRun?> GetAsync(Guid runId, CancellationToken cancellationToken = default);

    // The queued or running run of the case (AnalysisRun.IsActive), if any. A unique index
    // keeps it to one.
    Task<AnalysisRun?> GetActiveAsync(Guid caseId, CancellationToken cancellationToken = default);

    void Insert(AnalysisRun run);
}

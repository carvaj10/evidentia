namespace Evidentia.Modules.Analyses.PublicApi;

// What other modules may ask Analyses synchronously. No access check: the caller already did it.
public interface IAnalysesApi
{
    // Whether an analysis run of the case is queued or running. A run that stopped moving
    // (abandoned, see AnalysisRun.AbandonedAfter) does not count.
    Task<bool> IsAnalyzingAsync(Guid caseId, CancellationToken cancellationToken = default);
}

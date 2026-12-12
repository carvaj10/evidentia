using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

public static class AnalysisRunErrors
{
    // Same code as CaseErrors.NotFound (cataloged in CaseErrorCatalog): a case the user can't see
    // answers exactly as in the Cases module.
    public static Error CaseNotFound(Guid caseId) => Error.NotFound("Cases.NotFound", new { caseId });

    // One run at a time per case: pressing "Analyze" twice does not pay the engine twice.
    public static Error AlreadyRunning(Guid caseId) => Error.Conflict("Analyses.AlreadyRunning", new { caseId });

    public static readonly Error NoProcessedEvidence = Error.Problem("Analyses.NoProcessedEvidence");

    public static Error InvalidStatus(Guid runId, AnalysisRunStatus status) =>
        Error.Conflict("Analyses.InvalidStatus", new { runId, status });

    // The ai-engine read the request and refused it (too large, invalid): retrying won't help.
    public static readonly Error Rejected = Error.Problem("Analyses.Rejected");

    // The ai-engine did not answer, or answered wrongly, even after retrying.
    public static readonly Error AiEngineUnavailable = Error.Failure("Analyses.AiEngineUnavailable");

    // The run stopped moving (AnalysisRun.AbandonedAfter) and a new one replaced it.
    public static readonly Error Abandoned = Error.Failure("Analyses.Abandoned");
}

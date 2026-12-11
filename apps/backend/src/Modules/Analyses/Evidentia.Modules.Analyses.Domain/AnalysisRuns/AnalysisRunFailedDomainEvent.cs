using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

// ErrorCode is the catalog code of the reason (Analyses.AiEngineUnavailable, ...).
public sealed class AnalysisRunFailedDomainEvent(Guid runId, Guid caseId, string errorCode) : DomainEvent
{
    public Guid RunId { get; init; } = runId;

    public Guid CaseId { get; init; } = caseId;

    public string ErrorCode { get; init; } = errorCode;
}

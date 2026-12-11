using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

public sealed class AnalysisRunCompletedDomainEvent(Guid runId, Guid caseId) : DomainEvent
{
    public Guid RunId { get; init; } = runId;

    public Guid CaseId { get; init; } = caseId;
}

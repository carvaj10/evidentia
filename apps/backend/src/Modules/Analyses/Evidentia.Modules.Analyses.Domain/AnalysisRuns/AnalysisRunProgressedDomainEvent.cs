using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.AnalysisRuns;

// Done and Total count the documents of the run; in the Case step they stay at their final values.
public sealed class AnalysisRunProgressedDomainEvent(Guid runId, Guid caseId, AnalysisRunStep step, int done, int total)
    : DomainEvent
{
    public Guid RunId { get; init; } = runId;

    public Guid CaseId { get; init; } = caseId;

    public AnalysisRunStep Step { get; init; } = step;

    public int Done { get; init; } = done;

    public int Total { get; init; } = total;
}

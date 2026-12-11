using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.Analyses;

// A document analysis was stored: the frontend can show the evidence's findings.
public sealed class EvidenceAnalyzedDomainEvent(Guid analysisId, Guid caseId, Guid evidenceId) : DomainEvent
{
    public Guid AnalysisId { get; init; } = analysisId;

    public Guid CaseId { get; init; } = caseId;

    public Guid EvidenceId { get; init; } = evidenceId;
}

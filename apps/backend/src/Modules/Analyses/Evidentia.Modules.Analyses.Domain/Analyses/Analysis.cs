using Evidentia.Common.Domain;

namespace Evidentia.Modules.Analyses.Domain.Analyses;

// One agent's result, shaped like analysis.schema.json. Built only from a VerifiedReport and
// never edited afterwards: a new run writes new analyses. Stale tells the user that the case
// changed after a case analysis was written.
public sealed class Analysis : Entity
{
    private Analysis()
    {
    }

    public Guid CaseId { get; private set; }

    public Guid RunId { get; private set; }

    public AnalysisScope Scope { get; private set; }

    // Set when Scope is Document.
    public Guid? EvidenceId { get; private set; }

    public AnalysisAgent Agent { get; private set; }

    public string? Summary { get; private set; }

    // 0 to 1, as the engine reported it.
    public double? Confidence { get; private set; }

    public IReadOnlyList<Finding> Findings { get; private set; } = [];

    public IReadOnlyList<Contradiction> Contradictions { get; private set; } = [];

    public IReadOnlyList<TimelineEvent> Timeline { get; private set; } = [];

    public IReadOnlyList<Gap> Gaps { get; private set; } = [];

    public bool Stale { get; private set; }

    public static Analysis ForDocument(Guid caseId, Guid runId, Guid evidenceId, VerifiedReport report)
    {
        Analysis analysis = Create(caseId, runId, AnalysisScope.Document, evidenceId, report);
        analysis.Raise(new EvidenceAnalyzedDomainEvent(analysis.Id, caseId, evidenceId));

        return analysis;
    }

    public static Analysis ForCase(Guid caseId, Guid runId, VerifiedReport report) =>
        Create(caseId, runId, AnalysisScope.Case, evidenceId: null, report);

    // A document analysis never goes stale: an evidence's text does not change once extracted.
    public void MarkStale()
    {
        if (Scope is AnalysisScope.Case)
        {
            Stale = true;
        }
    }

    private static Analysis Create(Guid caseId, Guid runId, AnalysisScope scope, Guid? evidenceId, VerifiedReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        AgentReport content = report.Report;

        if (content.Confidence is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(report), content.Confidence, "Confidence must be between 0 and 1.");
        }

        return new Analysis
        {
            CaseId = caseId,
            RunId = runId,
            Scope = scope,
            EvidenceId = evidenceId,
            Agent = content.Agent,
            Summary = content.Summary,
            Confidence = content.Confidence,
            Findings = content.Findings,
            Contradictions = content.Contradictions,
            Timeline = content.Timeline,
            Gaps = content.Gaps,
        };
    }
}

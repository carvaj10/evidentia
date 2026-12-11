namespace Evidentia.Modules.Analyses.Domain.Analyses;

// What one ai-engine agent returned, before (or after) CitationVerifier.
public sealed record AgentReport(
    AnalysisAgent Agent,
    string? Summary,
    double? Confidence,
    IReadOnlyList<Finding> Findings,
    IReadOnlyList<Contradiction> Contradictions,
    IReadOnlyList<TimelineEvent> Timeline,
    IReadOnlyList<Gap> Gaps);

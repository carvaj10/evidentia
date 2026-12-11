using Evidentia.Modules.Analyses.Domain.Analyses;

namespace Evidentia.Modules.Analyses.Application.Analyses.GetCaseAnalyses;

// LatestRun: the last press of "Analyze" (null if never). Items: the analysis of each evidence
// that has one, then the case analyses of the last run that wrote them.
public sealed record CaseAnalysesResponse(AnalysisRunResponse? LatestRun, IReadOnlyList<AnalysisResponse> Items);

public sealed record AnalysisRunResponse(
    Guid Id,
    string Status,
    string Step,
    int DocumentsAnalyzed,
    int DocumentsTotal,
    string? FailureCode,
    DateTime CreatedAt,
    DateTime UpdatedAt);

// analysis.schema.json with the fields proposed in docs/cambios-fuera-del-backend/contratos.patch.
// evidence_ids (obsolete there) is filled from the citations, for clients of the current contract.
public sealed record AnalysisResponse(
    Guid Id,
    Guid CaseId,
    string Scope,
    Guid? EvidenceId,
    string Agent,
    string? Summary,
    IReadOnlyList<FindingResponse> Findings,
    IReadOnlyList<ContradictionResponse> Contradictions,
    IReadOnlyList<TimelineEventResponse> Timeline,
    IReadOnlyList<Gap> Gaps,
    bool Stale,
    double? Confidence,
    DateTime CreatedAt);

public sealed record FindingResponse(
    string Title,
    string? Detail,
    Severity Severity,
    IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<Citation> Citations);

public sealed record ContradictionResponse(
    string StatementA,
    string StatementB,
    string? Explanation,
    IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<Citation> Citations);

public sealed record TimelineEventResponse(
    DateTimeOffset Timestamp,
    string Description,
    Guid? EvidenceId,
    IReadOnlyList<Citation> Citations);

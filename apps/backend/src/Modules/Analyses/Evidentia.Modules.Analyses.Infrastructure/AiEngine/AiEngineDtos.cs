namespace Evidentia.Modules.Analyses.Infrastructure.AiEngine;

// analysis-request.schema.json (proposed in docs/cambios-fuera-del-backend), snake_case on the wire.
internal sealed record AnalysisRequestDto(string Scope, CaseDto Case, IReadOnlyList<EvidenceDto> Evidences);

internal sealed record CaseDto(
    Guid Id,
    string Title,
    string? Description,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

internal sealed record EvidenceDto(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string Sha256,
    string Status,
    IReadOnlyList<PageDto> Pages);

internal sealed record PageDto(int Number, string Text);

// analysis.schema.json as the engine writes it. Every field is optional and loosely typed here:
// AgentReportMapper drops what is malformed instead of failing the whole analysis.
internal sealed record AnalysisDto(
    string? Agent,
    string? Summary,
    double? Confidence,
    IReadOnlyList<FindingDto?>? Findings,
    IReadOnlyList<ContradictionDto?>? Contradictions,
    IReadOnlyList<TimelineEventDto?>? Timeline,
    IReadOnlyList<GapDto?>? Gaps);

internal sealed record FindingDto(string? Title, string? Detail, string? Severity, IReadOnlyList<CitationDto?>? Citations);

internal sealed record ContradictionDto(
    string? StatementA,
    string? StatementB,
    string? Explanation,
    IReadOnlyList<CitationDto?>? Citations);

internal sealed record TimelineEventDto(string? Timestamp, string? Description, IReadOnlyList<CitationDto?>? Citations);

internal sealed record GapDto(string? Title, string? Detail, string? Severity);

internal sealed record CitationDto(string? Source, string? EvidenceId, int? Page, string? Quote);

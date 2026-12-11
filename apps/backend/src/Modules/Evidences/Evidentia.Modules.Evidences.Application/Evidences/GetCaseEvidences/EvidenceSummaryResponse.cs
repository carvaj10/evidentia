namespace Evidentia.Modules.Evidences.Application.Evidences.GetCaseEvidences;

// Fields of packages/contracts/evidence.schema.json, without the text (see GetEvidence).
// FailureCode is an error catalog code while Status is "failed", and null otherwise.
public sealed record EvidenceSummaryResponse(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    string Status,
    string? FailureCode,
    EvidenceMetadataResponse? Metadata,
    DateTime CreatedAt,
    DateTime UpdatedAt);

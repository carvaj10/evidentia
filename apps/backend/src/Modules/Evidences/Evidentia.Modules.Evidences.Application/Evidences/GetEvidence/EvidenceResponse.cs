namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidence;

// Shape of packages/contracts/evidence.schema.json. Until the evidence is processed, Pages is empty
// and ExtractedText is null. ExtractedText joins the pages with a blank line; Pages is what the
// analyses cite (citation.page is a page Number). The contract's facts are not stored.
public sealed record EvidenceResponse(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    string Status,
    string? FailureCode,
    string? ExtractedText,
    IReadOnlyList<EvidencePageResponse> Pages,
    EvidenceMetadataResponse? Metadata,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record EvidencePageResponse(int Number, string Text);

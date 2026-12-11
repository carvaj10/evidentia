namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidence;

// Shape of packages/contracts/evidence.schema.json. ExtractedText joins the pages with a blank
// line; it is null until the evidence is processed. The contract also has pages[], content_type,
// size_bytes, failure_code and the dates: they are stored but not exposed yet.
public sealed record EvidenceResponse(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string Sha256,
    string Status,
    string? ExtractedText,
    EvidenceMetadataResponse? Metadata);

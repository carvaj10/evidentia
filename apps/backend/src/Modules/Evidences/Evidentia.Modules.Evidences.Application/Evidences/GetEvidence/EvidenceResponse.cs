namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidence;

// Shape of packages/contracts/evidence.schema.json. ExtractedText joins the pages with a blank
// line; it is null until the evidence is processed. The per-page text, the size and the failure
// code wait for the contract change (docs/cambios-fuera-del-backend).
public sealed record EvidenceResponse(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string Sha256,
    string Status,
    string? ExtractedText,
    EvidenceMetadataResponse? Metadata);

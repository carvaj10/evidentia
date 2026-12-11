namespace Evidentia.Modules.Evidences.Application.Evidences.GetCaseEvidences;

// Fields of packages/contracts/evidence.schema.json, without the extracted text (see GetEvidence).
public sealed record EvidenceSummaryResponse(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string Sha256,
    string Status,
    EvidenceMetadataResponse? Metadata);

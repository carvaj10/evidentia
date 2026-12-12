namespace Evidentia.Modules.Evidences.Application.Evidences.Extraction;

// Background message: send the evidence's file to the document engine. Enqueued after the
// upload (if Evidences:DocumentEngine:ExtractOnUpload) and by RequestEvidenceExtractionCommand.
public sealed record ExtractEvidence(Guid EvidenceId);

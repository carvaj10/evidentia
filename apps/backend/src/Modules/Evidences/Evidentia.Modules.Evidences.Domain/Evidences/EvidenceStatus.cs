namespace Evidentia.Modules.Evidences.Domain.Evidences;

// Values of evidence.schema.json "status": uploaded -> processing -> processed | failed.
// A failed evidence can go back to uploaded to retry the extraction.
public enum EvidenceStatus
{
    Uploaded,
    Processing,
    Processed,
    Failed,
}

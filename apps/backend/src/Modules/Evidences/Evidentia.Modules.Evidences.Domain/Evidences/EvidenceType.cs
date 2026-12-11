namespace Evidentia.Modules.Evidences.Domain.Evidences;

// Values of evidence.schema.json "type" (snake_case on the wire and in PostgreSQL).
public enum EvidenceType
{
    Pdf,
    Image,
    Whatsapp,
    Document,

    // Not inferred from the file: reserved for when the document engine classifies the content.
    Receipt,
}

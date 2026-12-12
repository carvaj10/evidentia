namespace Evidentia.Modules.Evidences.PublicApi;

// Type is the contract value of evidence.schema.json ("pdf", "image", "whatsapp"…).
public sealed record ProcessedEvidence(
    Guid Id,
    Guid CaseId,
    string Type,
    string FileName,
    string Sha256,
    IReadOnlyList<EvidencePageText> Pages);

// Number starts at 1: it is what a citation's "page" points to.
public sealed record EvidencePageText(int Number, string Text);

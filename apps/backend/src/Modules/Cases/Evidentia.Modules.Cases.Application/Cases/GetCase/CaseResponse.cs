namespace Evidentia.Modules.Cases.Application.Cases.GetCase;

// Shape of packages/contracts/case.schema.json (parties and evidence_ids come later).
public sealed record CaseResponse(
    Guid Id,
    string Title,
    string? Description,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

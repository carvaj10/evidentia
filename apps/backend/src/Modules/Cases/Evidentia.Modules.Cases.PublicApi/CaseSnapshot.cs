namespace Evidentia.Modules.Cases.PublicApi;

// Status is the contract value ("draft", "collecting"…). Description is what the user wrote: it
// can be cited by an analysis (citation source "description"). OwnerId: who created the case
// (Identity's user id), for rules that only the owner may break, like deleting another person's
// evidence.
public sealed record CaseSnapshot(
    Guid Id,
    Guid OwnerId,
    string Title,
    string? Description,
    string Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

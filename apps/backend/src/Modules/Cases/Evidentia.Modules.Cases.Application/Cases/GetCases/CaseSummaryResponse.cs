namespace Evidentia.Modules.Cases.Application.Cases.GetCases;

// IsOwner: false for the cases the user was invited to (the UI hides "invite" for those).
public sealed record CaseSummaryResponse(Guid Id, string Title, string Status, bool IsOwner, DateTime CreatedAt, DateTime UpdatedAt);

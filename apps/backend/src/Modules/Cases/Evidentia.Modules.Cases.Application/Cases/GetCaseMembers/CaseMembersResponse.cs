namespace Evidentia.Modules.Cases.Application.Cases.GetCaseMembers;

// CanInvite: whether the signed-in user may invite (only the owner).
public sealed record CaseMembersResponse(string OwnerEmail, bool CanInvite, IReadOnlyCollection<CaseMemberResponse> Members);

public sealed record CaseMemberResponse(string Email, DateTime InvitedAt);

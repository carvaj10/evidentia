using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.InviteCaseMember;

// Gives the person with that Google email access to the case. They don't need an account yet:
// the case shows up when they first sign in with that email.
public sealed record InviteCaseMemberCommand(Guid CaseId, string Email) : ICommand;

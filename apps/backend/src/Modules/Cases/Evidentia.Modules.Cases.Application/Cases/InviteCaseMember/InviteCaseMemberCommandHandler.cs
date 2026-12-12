using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.InviteCaseMember;

public sealed class InviteCaseMemberCommandHandler(
    ICaseRepository caseRepository,
    ICasesUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<InviteCaseMemberCommand>
{
    public async Task<Result> Handle(InviteCaseMemberCommand command, CancellationToken cancellationToken)
    {
        Case? @case = await caseRepository.GetWithMembersAsync(command.CaseId, cancellationToken);

        // Someone who can't see the case gets 404, not 403: it must not reveal that it exists.
        if (@case is null || !@case.CanBeSeenBy(currentUser.UserId, currentUser.Email))
        {
            return Result.Failure(CaseErrors.NotFound(command.CaseId));
        }

        Result<CaseMember> invitation = @case.Invite(command.Email, currentUser.UserId, dateTimeProvider.UtcNow);

        if (invitation.IsFailure)
        {
            return Result.Failure(invitation.Error);
        }

        caseRepository.AddMember(invitation.Value);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

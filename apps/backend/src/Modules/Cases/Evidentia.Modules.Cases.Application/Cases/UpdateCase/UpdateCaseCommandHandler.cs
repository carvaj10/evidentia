using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.UpdateCase;

public sealed class UpdateCaseCommandHandler(
    ICaseRepository caseRepository,
    ICasesUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : ICommandHandler<UpdateCaseCommand>
{
    public async Task<Result> Handle(UpdateCaseCommand command, CancellationToken cancellationToken)
    {
        Case? @case = await caseRepository.GetWithMembersAsync(command.CaseId, cancellationToken);

        // Someone who can't see the case gets 404, not 403: it must not reveal that it exists.
        if (@case is null || !@case.CanBeSeenBy(currentUser.UserId, currentUser.Email))
        {
            return Result.Failure(CaseErrors.NotFound(command.CaseId));
        }

        Result updated = @case.Update(currentUser.UserId, command.Title, command.Description);

        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

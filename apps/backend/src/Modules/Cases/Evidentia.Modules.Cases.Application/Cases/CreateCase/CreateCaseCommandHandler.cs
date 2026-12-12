using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.CreateCase;

public sealed class CreateCaseCommandHandler(
    ICaseRepository caseRepository,
    ICasesUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : ICommandHandler<CreateCaseCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCaseCommand command, CancellationToken cancellationToken)
    {
        var @case = Case.Create(currentUser.UserId, currentUser.Email, command.Title, command.Description);

        caseRepository.Insert(@case);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return @case.Id;
    }
}

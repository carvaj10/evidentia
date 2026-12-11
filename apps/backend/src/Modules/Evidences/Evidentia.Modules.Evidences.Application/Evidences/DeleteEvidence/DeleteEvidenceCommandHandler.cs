using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.PublicApi;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.DeleteEvidence;

public sealed class DeleteEvidenceCommandHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    ICasesApi casesApi,
    IAnalysesApi analysesApi,
    IEvidenceRepository evidenceRepository,
    IEvidencesUnitOfWork unitOfWork)
    : ICommandHandler<DeleteEvidenceCommand>
{
    public async Task<Result> Handle(DeleteEvidenceCommand command, CancellationToken cancellationToken)
    {
        if (!await caseAccessChecker.CanAccessAsync(command.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure(EvidenceErrors.CaseNotFound(command.CaseId));
        }

        Evidence? evidence = await evidenceRepository.GetAsync(command.EvidenceId, cancellationToken);

        // An evidence of another case answers like a missing one.
        if (evidence is null || evidence.CaseId != command.CaseId)
        {
            return Result.Failure(EvidenceErrors.NotFound(command.EvidenceId));
        }

        CaseSnapshot? @case = await casesApi.GetAsync(command.CaseId, cancellationToken);

        Result deleted = evidence.Delete(currentUser.UserId, isCaseOwner: @case?.OwnerId == currentUser.UserId);

        if (deleted.IsFailure)
        {
            return deleted;
        }

        // The run would analyze an evidence that no longer exists.
        if (await analysesApi.IsAnalyzingAsync(command.CaseId, cancellationToken))
        {
            return Result.Failure(EvidenceErrors.AnalysisInProgress);
        }

        evidenceRepository.Remove(evidence);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

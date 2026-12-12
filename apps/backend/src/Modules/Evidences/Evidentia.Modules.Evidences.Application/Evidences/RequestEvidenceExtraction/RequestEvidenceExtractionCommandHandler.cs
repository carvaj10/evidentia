using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Evidences.Extraction;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.RequestEvidenceExtraction;

public sealed class RequestEvidenceExtractionCommandHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IEvidenceRepository evidenceRepository,
    IEvidencesUnitOfWork unitOfWork,
    IMessageScheduler messageScheduler)
    : ICommandHandler<RequestEvidenceExtractionCommand>
{
    public async Task<Result> Handle(RequestEvidenceExtractionCommand command, CancellationToken cancellationToken)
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

        Result requested = evidence.RequestExtraction();

        if (requested.IsFailure)
        {
            return requested;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await messageScheduler.EnqueueAsync(new ExtractEvidence(evidence.Id), cancellationToken);

        return Result.Success();
    }
}

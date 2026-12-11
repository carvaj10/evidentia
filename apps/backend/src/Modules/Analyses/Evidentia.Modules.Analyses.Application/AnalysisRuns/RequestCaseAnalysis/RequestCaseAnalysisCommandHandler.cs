using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Evidences.PublicApi;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.RequestCaseAnalysis;

// Anyone who can see the case can analyze it. The run starts from AnalysisRunRequestedDomainEvent.
public sealed class RequestCaseAnalysisCommandHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IEvidencesApi evidencesApi,
    IAnalysisRunRepository runRepository,
    IAnalysesUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<RequestCaseAnalysisCommand, Guid>
{
    public async Task<Result<Guid>> Handle(RequestCaseAnalysisCommand command, CancellationToken cancellationToken)
    {
        if (!await caseAccessChecker.CanAccessAsync(command.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure<Guid>(AnalysisRunErrors.CaseNotFound(command.CaseId));
        }

        if (await evidencesApi.CountProcessedAsync(command.CaseId, cancellationToken) == 0)
        {
            return Result.Failure<Guid>(AnalysisRunErrors.NoProcessedEvidence);
        }

        AnalysisRun? active = await runRepository.GetActiveAsync(command.CaseId, cancellationToken);

        if (active is not null)
        {
            if (active.Abandon(dateTimeProvider.UtcNow).IsFailure)
            {
                return Result.Failure<Guid>(AnalysisRunErrors.AlreadyRunning(command.CaseId));
            }

            // Saved apart: the unique index allows one active run per case, and EF does not
            // promise to run this UPDATE before the INSERT below.
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var run = AnalysisRun.Request(command.CaseId, currentUser.UserId);
        runRepository.Insert(run);

        // Two presses at the same instant: the unique index rejects the second insert.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return run.Id;
    }
}

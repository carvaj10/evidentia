using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;

public sealed class AnalysisRunCompletedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<AnalysisRunCompletedDomainEvent>
{
    public Task Handle(AnalysisRunCompletedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.AnalysisCompleted,
            new { domainEvent.RunId },
            cancellationToken);
}

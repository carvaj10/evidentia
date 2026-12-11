using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;

public sealed class AnalysisRunProgressedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<AnalysisRunProgressedDomainEvent>
{
    public Task Handle(AnalysisRunProgressedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.AgentProgress,
            new { domainEvent.RunId, domainEvent.Step, domainEvent.Done, domainEvent.Total },
            cancellationToken);
}

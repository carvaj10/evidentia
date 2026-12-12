using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;

public sealed class AnalysisRunFailedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<AnalysisRunFailedDomainEvent>
{
    public Task Handle(AnalysisRunFailedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.AnalysisFailed,
            new { domainEvent.RunId, domainEvent.ErrorCode },
            cancellationToken);
}

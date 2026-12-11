using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Analyses.Domain.Analyses;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;

public sealed class EvidenceAnalyzedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<EvidenceAnalyzedDomainEvent>
{
    public Task Handle(EvidenceAnalyzedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceAnalyzed,
            new { domainEvent.AnalysisId, domainEvent.EvidenceId },
            cancellationToken);
}

using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Evidences.Application.Evidences.Extraction;

public sealed class EvidenceProcessedDomainEventHandler(
    ICaseEventPublisher caseEventPublisher,
    IEventBus eventBus,
    IDateTimeProvider dateTimeProvider)
    : IDomainEventHandler<EvidenceProcessedDomainEvent>
{
    public async Task Handle(EvidenceProcessedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        // The id of the domain event: a redelivery publishes the same integration event again.
        await eventBus.PublishAsync(
            new EvidenceProcessedIntegrationEvent(
                domainEvent.Id,
                dateTimeProvider.UtcNow,
                domainEvent.CaseId,
                domainEvent.EvidenceId),
            cancellationToken);

        await caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceProcessed,
            new { domainEvent.EvidenceId, domainEvent.Pages },
            cancellationToken);
    }
}

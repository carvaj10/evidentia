using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Application.Storage;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Evidences.Application.Evidences.DeleteEvidence;

// After the commit: the row is gone, now the file. Idempotent: deleting a missing file does
// nothing, and a redelivery publishes the same integration event (same id) again.
public sealed class EvidenceDeletedDomainEventHandler(
    IFileStorage fileStorage,
    IEventBus eventBus,
    ICaseEventPublisher caseEventPublisher,
    IDateTimeProvider dateTimeProvider)
    : IDomainEventHandler<EvidenceDeletedDomainEvent>
{
    public async Task Handle(EvidenceDeletedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        await fileStorage.DeleteAsync(domainEvent.StoragePath, cancellationToken);

        await eventBus.PublishAsync(
            new EvidenceDeletedIntegrationEvent(
                domainEvent.Id,
                dateTimeProvider.UtcNow,
                domainEvent.CaseId,
                domainEvent.EvidenceId),
            cancellationToken);

        await caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceDeleted,
            new { domainEvent.EvidenceId },
            cancellationToken);
    }
}

using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.EventBus;
using Evidentia.Common.Application.Messaging;
using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Cases.Application.Cases.UpdateCase;

public sealed class CaseDescriptionChangedDomainEventHandler(IEventBus eventBus, IDateTimeProvider dateTimeProvider)
    : IDomainEventHandler<CaseDescriptionChangedDomainEvent>
{
    // The id of the domain event: a redelivery publishes the same integration event again.
    public Task Handle(CaseDescriptionChangedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        eventBus.PublishAsync(
            new CaseDescriptionChangedIntegrationEvent(domainEvent.Id, dateTimeProvider.UtcNow, domainEvent.CaseId),
            cancellationToken);
}

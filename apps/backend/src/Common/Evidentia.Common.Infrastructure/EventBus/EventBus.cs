using Evidentia.Common.Application.EventBus;
using Wolverine;

namespace Evidentia.Common.Infrastructure.EventBus;

internal sealed class EventBus(IMessageBus bus) : IEventBus
{
    public async Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
        where T : IIntegrationEvent
    {
        await bus.PublishAsync(integrationEvent);
    }
}

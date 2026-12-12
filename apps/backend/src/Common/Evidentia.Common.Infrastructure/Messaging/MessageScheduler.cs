using Evidentia.Common.Application.Messaging;
using Wolverine;

namespace Evidentia.Common.Infrastructure.Messaging;

// Backed by Wolverine's PostgreSQL message store (opts.PersistMessagesWithPostgresql in
// Program.cs): an enqueued or scheduled message survives a restart and runs on exactly one node.
internal sealed class MessageScheduler(IMessageBus bus) : IMessageScheduler
{
    public async Task EnqueueAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
        where TMessage : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        await bus.PublishAsync(message);
    }

    public async Task ScheduleAsync<TMessage>(TMessage message, TimeSpan delay, CancellationToken cancellationToken = default)
        where TMessage : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        await bus.PublishAsync(message, new DeliveryOptions { ScheduleDelay = delay });
    }
}

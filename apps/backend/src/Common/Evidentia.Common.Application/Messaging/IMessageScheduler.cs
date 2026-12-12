namespace Evidentia.Common.Application.Messaging;

// Background work (e.g. running the case analysis after POST /analyze returns 202): enqueues a
// message on Wolverine's durable local queue - it survives a restart and is retried on failure.
public interface IMessageScheduler
{
    Task EnqueueAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
        where TMessage : class;

    Task ScheduleAsync<TMessage>(TMessage message, TimeSpan delay, CancellationToken cancellationToken = default)
        where TMessage : class;
}

namespace Evidentia.Common.Application.Realtime;

// Pushes a CaseEvent to every client watching a case (SignalR group of the case, fanned out
// across API instances through the Redis backplane). Called from handlers - typically domain
// event handlers - never from endpoints.
public interface ICaseEventPublisher
{
    Task PublishAsync(Guid caseId, string type, object? payload = null, CancellationToken cancellationToken = default);
}

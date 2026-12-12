using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Evidentia.Common.Infrastructure.Realtime;

// With the Redis backplane the group send reaches the clients of every API instance.
internal sealed class SignalRCaseEventPublisher(
    IHubContext<CaseEventsHub, ICaseEventsClient> hubContext,
    IDateTimeProvider dateTimeProvider)
    : ICaseEventPublisher
{
    public Task PublishAsync(Guid caseId, string type, object? payload = null, CancellationToken cancellationToken = default)
    {
        // Typed hub clients can't take a CancellationToken; honor it before sending at least.
        cancellationToken.ThrowIfCancellationRequested();

        var caseEvent = new CaseEvent(type, caseId, dateTimeProvider.UtcNow, payload);

        return hubContext.Clients.Group(CaseGroups.For(caseId)).ReceiveCaseEvent(caseEvent);
    }
}

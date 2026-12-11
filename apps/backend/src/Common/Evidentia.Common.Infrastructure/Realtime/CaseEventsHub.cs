using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Infrastructure.Authentication;
using Microsoft.AspNetCore.SignalR;

namespace Evidentia.Common.Infrastructure.Realtime;

// Real-time channel of the cases: it replaces the raw per-case WebSocket of the original plan.
// A signed-in client connects to the hub route and invokes JoinCase with the id of every case it
// is showing; from then on the server pushes each event of those cases through ReceiveCaseEvent.
//
// The hub only manages membership: events are never sent from here but from
// ICaseEventPublisher, called by application handlers.
public sealed class CaseEventsHub(ICaseAccessChecker caseAccessChecker) : Hub<ICaseEventsClient>
{
    public const string Route = "/hubs/cases";

    // Same answer for "does not exist" and "not yours", so the hub can't be used to probe ids.
    public const string CaseNotFoundMessage = "Cases.NotFound";

    public async Task JoinCase(Guid caseId)
    {
        Guid? userId = Context.User.GetUserId();
        string? email = Context.User.GetEmail();

        if (userId is null
            || email is null
            || !await caseAccessChecker.CanAccessAsync(caseId, userId.Value, email, Context.ConnectionAborted))
        {
            throw new HubException(CaseNotFoundMessage);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, CaseGroups.For(caseId), Context.ConnectionAborted);
    }

    public Task LeaveCase(Guid caseId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, CaseGroups.For(caseId));
}

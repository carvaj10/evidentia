using Evidentia.Common.Application.Realtime;

namespace Evidentia.Common.Infrastructure.Realtime;

// Methods the server invokes on connected clients. The method name is the SignalR target the
// frontend subscribes to: connection.on("ReceiveCaseEvent", (event) => ...).
public interface ICaseEventsClient
{
    Task ReceiveCaseEvent(CaseEvent caseEvent);
}

---
paths:
  - "src/**/Realtime/**/*.cs"
  - "src/Modules/**/*.Application/**/*Handler.cs"
  - "tests/**/Realtime/**/*.cs"
---

# Tiempo real (SignalR)

El frontend sigue en vivo el progreso de un caso (evidencias procesadas, agentes trabajando,
informe listo) a través de **SignalR**. SignalR reemplaza al WebSocket crudo `/ws/cases/{id}` del
plan original: aporta reconexión, grupos y fallback de transporte, y escala a varias instancias
con el backplane de Redis.

## Piezas (todas en Common)

| Pieza | Dónde | Qué hace |
|---|---|---|
| `CaseEvent(Type, CaseId, Timestamp, Payload)` | `Common.Application/Realtime` | El mensaje. Tiene la forma de `packages/contracts/event.schema.json` |
| `CaseEventTypes` | `Common.Application/Realtime` | Los tipos permitidos por el contrato (`evidence.processed`, `agent.progress`…) |
| `ICaseEventPublisher` | `Common.Application/Realtime` | Lo que usan los handlers para emitir |
| `CaseEventsHub` (`/hubs/cases`) | `Common.Infrastructure/Realtime` | Solo gestiona la membresía: `JoinCase` y `LeaveCase` |
| `ICaseEventsClient.ReceiveCaseEvent` | `Common.Infrastructure/Realtime` | El método que recibe el cliente |
| `SignalRCaseEventPublisher` | `Common.Infrastructure/Realtime` | Envía al grupo `case:{caseId}` |

## Protocolo

1. El cliente se conecta a `/hubs/cases` (WebSockets, con fallback a SSE o long polling).
2. Invoca `JoinCase(caseId)` por cada caso que muestra, y `LeaveCase(caseId)` al salir.
3. Recibe cada evento en `ReceiveCaseEvent`, en snake_case:

```json
{
  "type": "evidence.processed",
  "case_id": "0193f6a2-...",
  "timestamp": "2026-12-10T19:30:55.123Z",
  "payload": { "evidence_id": "0193f6a3-...", "pages": 12 }
}
```

## Emitir un evento

```csharp
public sealed class EvidenceProcessedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<EvidenceProcessedDomainEvent>
{
    public Task Handle(EvidenceProcessedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceProcessed,
            new { domainEvent.EvidenceId, domainEvent.Pages },
            cancellationToken);
}
```

- Se emite **después del commit**: desde un domain event handler o desde el handler de un mensaje
  en segundo plano, cuando el dato ya está guardado. Nunca antes de `SaveChangesAsync`, porque el
  frontend recargaría un estado que todavía no existe.
- ❌ No se emite desde un endpoint ni desde el hub.
- El **tipo** sale siempre de `CaseEventTypes`, nunca de un string suelto.
- El **payload** es un objeto anónimo o un record pequeño y se serializa en snake_case. Lleva ids y
  datos de progreso, **no** el recurso completo: el frontend recarga por REST lo que necesita.
  Nunca lleva textos de evidencias ni datos personales.
- Publicar no es transaccional y no se reintenta por cliente. Un cliente desconectado pierde el
  evento: al reconectar, el frontend debe recargar el estado por REST. Los eventos **avisan**, no
  son la fuente de verdad.
- **El orden no está garantizado.** Cada domain event se atiende en su propio handler en segundo
  plano: un `agent.progress` puede llegar después de `analysis.completed`. Una prueba espera todos
  los eventos que le importan, sin suponer un orden.

### Eventos que se emiten hoy

| Tipo | Cuándo | Payload |
|---|---|---|
| `evidence.uploaded` | se subió una evidencia | `evidence_id` |
| `evidence.processed` | el motor extrajo su texto | `evidence_id`, `pages` |
| `evidence.failed` | la extracción falló | `evidence_id`, `error_code` |
| `evidence.deleted` (propuesto) | se borró una evidencia | `evidence_id` |
| `agent.progress` | una corrida de análisis avanzó | `run_id`, `step` (`documents` o `case`), `done`, `total` (documentos) |
| `evidence.analyzed` (propuesto) | una evidencia tiene su análisis | `analysis_id`, `evidence_id` |
| `analysis.completed` (propuesto) | la corrida terminó | `run_id` |
| `analysis.failed` (propuesto) | la corrida falló | `run_id`, `error_code` |

Los tipos «propuestos» están en `CaseEventTypes` antes que en el contrato: esperan el PR de
`docs/cambios-fuera-del-backend/contratos.patch`.

## Agregar un tipo de evento

Es un **cambio de contrato**:

1. Actualizar `packages/contracts/event.schema.json` en su propio PR, aprobado por todo el equipo.
2. Agregar la constante en `CaseEventTypes`.
3. Emitirla desde el handler correspondiente y escribir su test.

La skill `add-realtime-event` tiene el paso a paso.

## Escalado y Redis

- Con Redis, `AddStackExchangeRedis` usa el prefijo de canal `evidentia`: un `PublishAsync` en
  cualquier instancia llega a los clientes conectados a todas.
- Sin Redis al arrancar (solo en desarrollo), SignalR funciona en una sola instancia.
- Con varias instancias detrás de un balanceador, hacen falta **sticky sessions**, salvo que los
  clientes usen solo WebSockets con `skipNegotiation`.

## Cliente (frontend, ilustrativo)

```ts
import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";

const connection = new HubConnectionBuilder()
  // The session cookie travels by itself; the header is the CSRF guard (negotiate is a POST).
  .withUrl(`${API_URL}/hubs/cases`, { withCredentials: true, headers: { "X-Evidentia-Client": "web" } })
  .withAutomaticReconnect()
  .configureLogging(LogLevel.Warning)
  .build();

connection.on("ReceiveCaseEvent", (event: CaseEvent) => { /* event.type, event.case_id, event.payload */ });
connection.onreconnected(() => connection.invoke("JoinCase", caseId)); // groups are lost on reconnect

await connection.start();
await connection.invoke("JoinCase", caseId);
```

Los grupos **no sobreviven a una reconexión**: el cliente debe volver a llamar a `JoinCase` en
`onreconnected`. El CORS (`Cors:AllowedOrigins`) ya permite credenciales para el origen del
frontend.

## Seguridad

- El hub exige sesión (cookie): sin ella, el negotiate responde 401.
- `JoinCase` comprueba el acceso con `ICaseAccessChecker` (dueño o invitado, ver `auth.md`). Si
  el usuario no ve el caso, lanza `HubException("Cases.NotFound")` y no lo une al grupo.
- Aun así, el payload no lleva datos sensibles: solo avisa, y el frontend recarga por REST.

## Pruebas

`tests/Evidentia.IntegrationTests/Realtime/CaseEventsHubTests.cs` es la plantilla:

- `Factory.CreateHubConnection(CaseEventsHub.Route, session)` conecta un cliente real al
  `TestServer` (por long polling) con la cookie de un `TestSession` (`SignInAsync()`). El caso que
  se une debe ser de ese usuario.
- Se invoca `JoinCase`, se publica con `ICaseEventPublisher` y se espera `ReceiveCaseEvent` con un
  `TaskCompletionSource` y un timeout.
- Se comprueba la forma snake_case (`case_id`, `payload.evidence_id`) y que un caso no recibe
  eventos de otro.

Para un handler que emite eventos basta un **unitario** con un mock de `ICaseEventPublisher`:
`Received(1).PublishAsync(caseId, CaseEventTypes.X, Arg.Any<object?>(), Arg.Any<CancellationToken>())`.

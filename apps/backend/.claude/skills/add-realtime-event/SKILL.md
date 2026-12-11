---
name: add-realtime-event
description: Hace que un hecho del backend de Evidentia llegue en tiempo real al frontend por SignalR (hub /hubs/cases, método ReceiveCaseEvent). Cubre el tipo de evento del contrato, el domain event handler que lo emite después del commit, el payload en snake_case y sus pruebas. Úsala cuando pidan notificar al frontend, emitir un evento en vivo o mostrar progreso de evidencias, agentes o informes.
argument-hint: <qué notificar, p. ej. "evidence.failed cuando falla la extracción">
---

# Emitir un evento en tiempo real

El canal y sus reglas están en `.claude/rules/realtime.md`. En resumen, el frontend se une al
grupo de un caso (`JoinCase`) y recibe cada `CaseEvent` en `ReceiveCaseEvent`. El backend emite
con `ICaseEventPublisher` **después** de guardar.

## 1. ¿El tipo ya existe en el contrato?

Revisa `CaseEventTypes` (`Common.Application/Realtime`) y `packages/contracts/event.schema.json`.

- **Existe** (`evidence.uploaded`, `evidence.processed`, `evidence.failed`, `agent.started`,
  `agent.progress`, `agent.completed`, `report.ready`): sigue al paso 2.
- **Propuesto** (`evidence.deleted`, `evidence.analyzed`, `analysis.completed`, `analysis.failed`): ya está en
  `CaseEventTypes` y en el parche de `docs/cambios-fuera-del-backend/contratos.patch`, a la espera
  del PR de contratos. Se puede usar.
- **No existe**: es un **cambio de contrato**. Para y avisa al usuario: el schema se actualiza
  primero, en su propio PR aprobado por todo el equipo. Solo después se agrega la constante a
  `CaseEventTypes`, con el mismo string exacto.

## 2. El hecho como domain event

La entidad emite un domain event cuando ocurre el hecho, por ejemplo con
`Raise(new EvidenceFailedDomainEvent(Id, CaseId, reason))` dentro de `MarkFailed`. Si ese domain
event no existe, créalo siguiendo `domain.md`. El evento lleva el `CaseId`: lo necesita el grupo
de SignalR.

## 3. El handler que emite

En el Application del módulo, junto al caso de uso que origina el hecho:

```csharp
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.Extraction;

public sealed class EvidenceFailedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<EvidenceFailedDomainEvent>
{
    public Task Handle(EvidenceFailedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceFailed,
            new { domainEvent.EvidenceId, domainEvent.ErrorCode },
            cancellationToken);
}
```

- Es `public sealed`, porque Wolverine lo exige.
- Corre después del commit, en la cola durable. Si se reintenta, el evento puede llegar dos veces,
  y el frontend debe tolerarlo: como el evento solo avisa, recarga por REST.
- El **payload** es pequeño: ids, contadores y códigos. Llega en snake_case
  (`{ "evidence_id": ..., "error_code": ... }`).
  - ❌ No lleva textos de evidencias, datos personales ni el recurso completo: el evento solo
    avisa, y el frontend recarga por REST (que sí filtra por acceso).
  - Si el payload es una estructura reutilizada, usa un `sealed record` en lugar del objeto
    anónimo.
- Para el progreso de un trabajo largo (`agent.progress`), emite desde el handler del mensaje en
  segundo plano a medida que avanza, con un payload como `{ agent, step, percent }`. No lo hagas
  en cada iteración si son cientos: agrupa.

## 4. Pruebas

- **Unitaria** del handler (skill `add-tests`):

```csharp
[Fact]
public async Task Handle_Should_PublishEvidenceFailed_ForTheCase()
{
    // Arrange
    ICaseEventPublisher publisher = Substitute.For<ICaseEventPublisher>();
    var domainEvent = new EvidenceFailedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), "Evidences.ExtractionFailed");

    // Act
    await new EvidenceFailedDomainEventHandler(publisher).Handle(domainEvent, CancellationToken.None);

    // Assert
    await publisher.Received(1).PublishAsync(
        domainEvent.CaseId, CaseEventTypes.EvidenceFailed, Arg.Any<object?>(), Arg.Any<CancellationToken>());
}
```

- **Integración** (skill `add-integration-tests`), cuando el flujo completo aporta: conecta un
  `HubConnection` (`Factory.CreateHubConnection(CaseEventsHub.Route, session)`, con un caso de
  ese usuario), llama a `JoinCase`,
  dispara el caso de uso con `SendAsync` y espera el `ReceiveCaseEvent` con un timeout.
  Comprueba `type`, `case_id` y los campos del payload. La plantilla es
  `tests/Evidentia.IntegrationTests/Realtime/CaseEventsHubTests.cs`.

## 5. Frontend

Avisa en el PR de qué evento nuevo se emite y con qué payload, para que el frontend lo consuma
(`connection.on("ReceiveCaseEvent", ...)`, filtrando por `event.type`).

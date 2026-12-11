---
paths:
  - "src/**/*.cs"
---

# Patrones del proyecto

Esta regla resume los patrones transversales y **por qué** existen. El detalle de cada capa está
en su propia regla.

## 1. Result en lugar de excepciones

```csharp
Result<Case> result = Case.Create(...);        // domain
if (result.IsFailure)
{
    return Result.Failure<Guid>(result.Error);  // handler propagates
}

return result.Match(Results.Ok, ApiResults.Problem);   // endpoint translates
```

- Un fallo esperado (no existe, estado inválido, regla de negocio) es un `Result.Failure`. Una
  excepción es algo inesperado (la base caída, un bug).
- `Result<T>` tiene una conversión implícita desde `T`, así que `return @case.Id;` basta.
- `Error` tiene **igualdad por valor** sobre `Code`, `Type` y `Parameters`. Por eso los tests
  pueden hacer `result.Error.ShouldBe(CaseErrors.NotFound(id))`.
- Para logs se usa `error.ToDebugString()`. El texto para el usuario sale del catálogo, nunca del
  backend.

## 2. Unit of Work por módulo

Cada módulo define un marcador (`ICasesUnitOfWork : IUnitOfWork`) que implementa su DbContext, y
los handlers inyectan **ese** marcador.

**Por qué.** Si dos módulos registraran `IUnitOfWork` a secas, el contenedor resolvería en
silencio **el último registrado**, y un handler de Cases guardaría en el DbContext de Reports.
Esto pasó de verdad en un proyecto hermano, y no falla ni al compilar ni al arrancar.

Para una transacción explícita (pocas veces hace falta, porque `SaveChangesAsync` ya es atómico):

```csharp
await using DbTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
// ... several SaveChangesAsync ...
await transaction.CommitAsync(cancellationToken);
```

## 3. CQRS

| | Commands | Queries |
|---|---|---|
| Acceso | repositorios + EF Core (tracking) | Dapper + `IDbConnectionFactory` |
| Devuelve | `Result` / `Result<Id>` | `Result<{X}Response>` / `Result<PagedList<T>>` |
| Validator | sí | solo si tiene parámetros que validar |
| Se prueba con | unitarios (mocks) + integración | integración |

## 4. Domain events: `PublishAsync`, nunca `InvokeAsync`

`PublishDomainEventsInterceptor` publica los eventos de las entidades **después** de
`SaveChanges`, con `bus.PublishAsync`.

- Un evento puede tener cero handlers mientras se construye una funcionalidad. `PublishAsync` lo
  tolera; `InvokeAsync` lanzaría `IndeterminateRoutesException` **después** del commit y tumbaría
  un request cuyo cambio ya se guardó.
- Con `UseDurableLocalQueues`, los handlers corren en segundo plano y con reintentos, así que
  deben ser **idempotentes**.

## 5. Integration events

Un módulo avisa a otro que algo pasó, sin conocerlo:

```csharp
// Evidences.PublicApi
public sealed class EvidenceProcessedIntegrationEvent(Guid id, DateTime occurredOnUtc, Guid caseId, Guid evidenceId)
    : IntegrationEvent(id, occurredOnUtc)
{
    public Guid CaseId { get; init; } = caseId;
    public Guid EvidenceId { get; init; } = evidenceId;
}
```

Se publica con `IEventBus.PublishAsync` desde un domain event handler. Lo consume, en otro
módulo, una clase `public sealed class ...Handler` con `Handle(evento, ct)`, que debe ser
idempotente.

## 6. Mediador: `ISender` sobre Wolverine

```csharp
Result<Guid> result = await sender.Send(new CreateCaseCommand(...), cancellationToken);
```

`Sender` valida y después ejecuta `IMessageBus.InvokeAsync`. No hay MediatR ni pipeline
behaviors: lo transversal vive en `Sender`.

## 7. Trabajo en segundo plano

`IMessageScheduler.EnqueueAsync(message)` o `ScheduleAsync(message, delay)` encolan un mensaje en
la cola durable de Wolverine. Su handler hace el trabajo largo (llamar a un motor) fuera del
request HTTP.

## Flujo completo de un caso (cómo encajan las piezas)

```
1. POST /api/cases                         → CreateCaseCommand → Case (draft)
2. POST /api/cases/{id}/evidences (file)   → UploadEvidenceCommand
       ├─ IFileStorage.SaveAsync("cases/{caseId}/evidences/{evidenceId}.pdf")
       ├─ Evidence (uploaded) + SaveChanges
       └─ EvidenceUploadedDomainEvent
            ├─ ICaseEventPublisher: evidence.uploaded                     → frontend
            └─ IMessageScheduler.EnqueueAsync(ExtractEvidence)
3. ExtractEvidenceHandler (background)     → document-engine (relative path on the shared volume)
       ├─ OK    → Evidence.MarkProcessed(...)  → evidence.processed       → frontend
       │            └─ EvidenceProcessedIntegrationEvent → Analyses: case analyses stale
       └─ error → Evidence.MarkFailed(...)     → evidence.failed          → frontend
4. POST /api/cases/{id}/analyze            → RequestCaseAnalysisCommand → AnalysisRun (queued), 202
       └─ AnalysisRunRequestedDomainEvent → EnqueueAsync(ContinueAnalysisRun)
5. ContinueAnalysisRunHandler (background) → ai-engine, ONE call per message
       ├─ next evidence without analysis → investigator → CitationVerifier
       │     → Analysis (document) + agent.progress + evidence.analyzed   → frontend
       │     → EnqueueAsync(ContinueAnalysisRun) after the commit
       ├─ none left → case workflow → one Analysis (case) per agent
       │     → AnalysisRun completed → analysis.completed                 → frontend
       └─ engine error → AnalysisRun failed → analysis.failed             → frontend
6. Report generated                        → IFileStorage + report.ready  → frontend
```

Cada flecha hacia el frontend sale de `ICaseEventPublisher` después del commit (`realtime.md`).
Las llamadas a los motores nunca bloquean un request HTTP.

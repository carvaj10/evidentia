---
paths:
  - "src/Modules/**/*.Application/**/*.cs"
  - "src/Common/Evidentia.Common.Application/**/*.cs"
---

# Capa Application

Los casos de uso, con CQRS: los **commands** cambian estado (EF Core, repositorios y unit of work)
y las **queries** solo leen (Dapper). Se despachan con `ISender`, que está implementado sobre
Wolverine. No se usa MediatR.

> Los ejemplos con `Case` son ilustrativos. Las plantillas completas están en la skill
> `add-feature`.

## Estructura: una carpeta por caso de uso

```
Evidentia.Modules.{Module}.Application/
├── Abstractions/Data/I{Module}UnitOfWork.cs   # ya existe
├── {Aggregate}/
│   ├── CreateCase/
│   │   ├── CreateCaseCommand.cs
│   │   ├── CreateCaseCommandHandler.cs
│   │   └── CreateCaseCommandValidator.cs
│   ├── GetCase/
│   │   ├── GetCaseQuery.cs
│   │   ├── GetCaseQueryHandler.cs
│   │   └── CaseResponse.cs                    # cada slice tiene su propio Response
│   └── CaseCreatedDomainEventHandler.cs       # o dentro del slice que lo origina
└── AssemblyReference.cs
```

## Commands

```csharp
public sealed record CreateCaseCommand(string Title, string? Description) : ICommand<Guid>;

public sealed class CreateCaseCommandHandler(
    ICaseRepository caseRepository,
    ICasesUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : ICommandHandler<CreateCaseCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCaseCommand command, CancellationToken cancellationToken)
    {
        var @case = Case.Create(currentUser.UserId, currentUser.Email, command.Title, command.Description);

        caseRepository.Insert(@case);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return @case.Id;
    }
}
```

- Un `ICommand` devuelve `Result` (el endpoint responde 204). Un `ICommand<T>` devuelve
  `Result<T>` (normalmente el `Id` creado; el endpoint responde 200).
- El handler sigue este orden:
  1. carga con los repositorios;
  2. aplica las reglas de negocio (`Result.Failure` con el error del dominio);
  3. llama a la entidad;
  4. hace `SaveChangesAsync`.
- Usa el **`I{Module}UnitOfWork` de su módulo**, nunca `IUnitOfWork` a secas (el porqué está en
  `patterns.md`).
- ❌ Ningún command usa Dapper ni SQL crudo.
- El usuario sale de **`ICurrentUser`**. ❌ Nunca un `UserId`/`OwnerId` en el command (ver
  `auth.md`). Si el command toca un caso, primero comprueba que el usuario lo ve
  (`Case.CanBeSeenBy`) y si no, devuelve `CaseErrors.NotFound`.

## Queries (Dapper)

```csharp
public sealed record GetCaseQuery(Guid CaseId) : IQuery<CaseResponse>;

public sealed class GetCaseQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCaseQuery, CaseResponse>
{
    public async Task<Result<CaseResponse>> Handle(GetCaseQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 id AS {nameof(CaseResponse.Id)},
                 title AS {nameof(CaseResponse.Title)},
                 description AS {nameof(CaseResponse.Description)},
                 status::text AS {nameof(CaseResponse.Status)},
                 created_at AS {nameof(CaseResponse.CreatedAt)},
                 updated_at AS {nameof(CaseResponse.UpdatedAt)}
             FROM cases.cases
             WHERE id = @CaseId
             """;

        CaseResponse? response = await connection.QuerySingleOrDefaultAsync<CaseResponse>(
            new CommandDefinition(sql, query, cancellationToken: cancellationToken));

        if (response is null)
        {
            return Result.Failure<CaseResponse>(CaseErrors.NotFound(query.CaseId));
        }

        return response;
    }
}
```

- El SQL va en snake_case, **con el schema calificado** (`cases.cases`), y lleva alias con
  `nameof()` hacia la propiedad del Response.
- Se usa `CommandDefinition` para pasar el `CancellationToken`. Si sus propiedades coinciden con los
  `@Parametros`, la propia query sirve de parámetros.
- **Enums nativos**: se seleccionan con `::text`, y el Response los expone como `string`. El valor
  ya es el del contrato (`"collecting"`).
- Un listado devuelve `PagedList<T>` y la query implementa `IPagedQuery`, con `LIMIT`/`OFFSET` y
  un `COUNT(*)` aparte.
- ❌ Una query no usa el `DbContext`, no cambia estado y no devuelve entidades del dominio.
- El SQL **solo** se prueba con tests de integración (ver `testing.md`).

## Validators (FluentValidation)

```csharp
internal sealed class CreateCaseCommandValidator : AbstractValidator<CreateCaseCommand>
{
    public CreateCaseCommandValidator()
    {
        RuleFor(c => c.Title)
            .NotEmpty()
            .WithErrorCode(ValidationCodes.Required)
            .WithState(_ => new { field = "title" })
            .MaximumLength(200)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = "title", max = 200 });
    }
}
```

- Son `internal sealed`. Se registran solos (`AddApplication`) y los ejecuta `Sender` **antes** del
  handler. Si fallan, el handler no corre.
- Usan siempre los códigos genéricos de `ValidationCodes` más `.WithState(...)`. Hay que repetir
  `.WithErrorCode` y `.WithState` después de **cada** validador de la cadena.
- `field` lleva el **nombre del campo tal como lo ve el cliente**, en snake_case (`"title"`,
  `"case_id"`), porque el frontend lo usa para marcar el input.
- ❌ No se usa `.WithMessage(...)`: `Sender` no lo lee.
- ❌ No validan reglas de negocio ni tocan la base. Eso va en el handler o en el dominio.
- Si ningún código encaja, se agrega uno a `ValidationCodes` con su entrada en
  `ValidationErrorCatalog`.

## Handlers: siempre `public sealed`

Wolverine genera código para cada handler y **exige que la clase y su `Handle` sean públicos**. Un
handler `internal` compila, pero falla en runtime (`IndeterminateRoutesException`). Esto aplica a
los command, query, domain event e integration event handlers, y a los handlers de mensajes en
segundo plano. Los validators sí pueden ser `internal`.

En `Handle(TRequest request, CancellationToken cancellationToken)` el token **no** lleva
`= default`. En las interfaces de repositorio y de servicio, sí.

## Domain event handlers

```csharp
public sealed class CaseCreatedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<CaseCreatedDomainEvent>
{
    public async Task Handle(CaseCreatedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        // Side effects after the commit: real-time push, integration event, etc.
    }
}
```

- Corren **después del commit**, en la cola durable. Pueden reintentarse, así que deben ser
  idempotentes.
- Son el lugar para publicar eventos en tiempo real (`realtime.md`) y para traducir un hecho del
  módulo a un integration event (`IEventBus`).

## Integration event handlers (otro módulo)

Es una clase `public sealed` terminada en `Handler`, con
`public Task Handle(XIntegrationEvent e, CancellationToken ct)`. Wolverine la descubre por
convención. El evento viene del `PublicApi` del módulo que lo publica. Debe ser **idempotente**:
la entrega es al menos una vez.

## Trabajo en segundo plano (llamadas largas a los motores)

Un análisis con IA puede tardar minutos, y la extracción de un PDF, decenas de segundos. **Nunca
se espera dentro del request HTTP.**

1. El command cambia el estado y guarda. Un domain event handler encola el mensaje después del
   commit: `await messageScheduler.EnqueueAsync(new ContinueAnalysisRun(runId), cancellationToken);`.
   El endpoint responde 202 o 200 de inmediato.
2. Un handler `public sealed class ContinueAnalysisRunHandler` con
   `Handle(ContinueAnalysisRun message, CancellationToken ct)` llama al motor, guarda el resultado y
   emite eventos en tiempo real desde los domain events.
3. La cola es durable (PostgreSQL, schema `wolverine`): sobrevive a un reinicio y se reintenta con
   `RetryWithCooldown`. Un error que no deba reintentarse es una `InvalidOperationException`.
4. **Wolverine cancela un handler a los 15 minutos.** Un trabajo de varias llamadas largas se parte
   en **una llamada por mensaje**: cada handler guarda su paso y encola el siguiente después del
   commit. Un mensaje repetido debe saltarse lo que ya está guardado (la plantilla es
   `ContinueAnalysisRunHandler`).
5. Si el trabajo muere después de agotar sus reintentos, el estado se queda "en curso". Hay que
   poder salir de ahí: cada paso mueve `UpdatedAt` y un estado que no se mueve durante un tiempo
   se da por abandonado (`AnalysisRun.AbandonedAfter`).

Los mensajes son `sealed record` en la carpeta del caso de uso. No son commands: no pasan por
`Sender` ni por los validators.

## `Sender`: el pipeline centralizado

`Sender` (en `Common.Infrastructure/Messaging`) hace todo lo transversal: valida con
FluentValidation, invoca con `IMessageBus.InvokeAsync`, envuelve las excepciones en
`EvidentiaException` y registra cada fallo con `ErrorCode`, `Module` y el body redactado. **No se
crean pipeline behaviors**: lo transversal nuevo se agrega en `Sender`.

## Otras reglas

- **Hora**: se usa `IDateTimeProvider.UtcNow`. ❌ No `DateTime.UtcNow` en handlers.
- **Caché**: `ICacheService` con claves `{module}:{entity}:{id}`. Cada command que cambia los datos
  invalida la misma clave. Si no se pueden enumerar las claves afectadas, no se cachea.
- **Archivos**: `IFileStorage`, con rutas relativas como `cases/{caseId}/evidences/{evidenceId}.pdf`.
- **Correo y SMS**: `IEmailSender` e `ISmsSender`, **solo desde un handler en segundo plano**. El
  command encola un mensaje con `IMessageScheduler` y ese handler envía. Si el envío devuelve un
  `Result.Failure`, se registra y no se reintenta. Si lanza una excepción, Wolverine reintenta: el
  handler debe tolerar que el mismo correo salga dos veces, o guardar que ya lo envió.
- **Otros módulos**: solo se usan su `PublicApi` o sus integration events.
- **Acceso a un caso desde otro módulo**: `ICaseAccessChecker.CanAccessAsync(caseId, userId, email)`.
- **Queries de casos**: filtran con `CaseAccessSql.VisibleToUser` (parámetros `@UserId` y
  `@Email` de `ICurrentUser`). Una query sin ese filtro expone casos ajenos.

## Checklist

- **Command**:
  - [ ] Command, Handler (`public sealed`) y Validator (`internal sealed`).
  - [ ] El handler usa repositorios y `I{Module}UnitOfWork`, y devuelve `Result`.
  - [ ] Tests unitarios del handler y del validator, más integración (`testing.md`).
- **Query**:
  - [ ] Query, Handler (`public sealed`) y su propio Response.
  - [ ] Dapper con schema calificado y `nameof()`.
  - [ ] Tests de integración (el SQL no tiene unitarios).

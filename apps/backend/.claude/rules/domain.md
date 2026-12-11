---
paths:
  - "src/Modules/**/*.Domain/**/*.cs"
  - "src/Common/Evidentia.Common.Domain/**/*.cs"
---

# Capa Domain

La lógica de negocio pura de cada módulo. No conoce EF Core, ni HTTP, ni Wolverine. Las entidades
tienen comportamiento y protegen sus invariantes.

> Los ejemplos con `Case` son **ilustrativos** y están simplificados. La entidad real
> (`Evidentia.Modules.Cases.Domain/Cases/Case.cs`) además tiene dueño (`OwnerId`, `OwnerEmail`) e
> invitados (`Members`), y se crea con `Case.Create(ownerId, ownerEmail, title, description)`.

## Estructura

```
Evidentia.Modules.{Module}.Domain/
└── {Aggregate}/                     # p. ej. Cases/
    ├── {Entity}.cs                  # Case.cs
    ├── {Entity}Status.cs            # CaseStatus.cs (si aplica)
    ├── {Entity}Errors.cs            # CaseErrors.cs
    ├── {Entity}ErrorCatalog.cs      # CaseErrorCatalog.cs (textos ES/EN)
    ├── {Entity}{Hecho}DomainEvent.cs
    └── I{Entity}Repository.cs
```

## `Entity` (Common.Domain)

```csharp
public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.CreateVersion7();   // UUID v7: ordenable por tiempo
    public DateTime CreatedAt { get; private set; }                     // los fija el interceptor
    public DateTime UpdatedAt { get; private set; }
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.ToList();
    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
```

- **Un solo `Id`, de tipo `Guid` v7.** Es la PK y también el id que se expone en la API (`id`,
  `case_id`). No existe la pareja `long Id` + `Guid ExternalId` de otros proyectos. Lo genera la
  propia entidad, sin ir a la base.
- `CreatedAt` y `UpdatedAt` los rellena `AuditableEntitySaveChangesInterceptor`. **Nunca** se
  asignan a mano, ni en la entidad ni en el handler.
- `DomainEvents` es una propiedad calculada, así que EF no la mapea y no hace falta `Ignore`.

## Creación con factory method

```csharp
public sealed class Case : Entity
{
    private Case()
    {
    }

    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public CaseStatus Status { get; private set; }

    public static Case Create(string title, string? description)
    {
        var @case = new Case
        {
            Title = title,
            Description = description,
            Status = CaseStatus.Draft,
        };

        @case.Raise(new CaseCreatedDomainEvent(@case.Id));

        return @case;
    }
}
```

- El constructor privado no lleva parámetros, y las propiedades usan `private set`.
- `Create` devuelve **`Result<T>` solo si puede fallar** por una invariante de negocio. Si no hay
  nada que validar, devuelve la entidad sin más.
- La forma de la entrada (vacío, longitud, formato) la valida el validator de Application, no la
  entidad.

## Comportamiento, no setters

```csharp
public Result StartAnalysis()
{
    if (Status is not CaseStatus.Collecting)
    {
        return Result.Failure(CaseErrors.InvalidStatusTransition(Id, Status, CaseStatus.Analyzing));
    }

    Status = CaseStatus.Analyzing;
    Raise(new CaseAnalysisStartedDomainEvent(Id));

    return Result.Success();
}

public void Rename(string title)
{
    if (Title == title)
    {
        return; // nothing changed: no write, no event
    }

    Title = title;
}
```

## Domain events

```csharp
public sealed class CaseCreatedDomainEvent(Guid caseId) : DomainEvent
{
    public Guid CaseId { get; init; } = caseId;
}
```

- Se emiten para hechos que **alguien más necesita conocer**: un cambio de estado, algo que deba
  llegar en tiempo real al frontend u otro módulo que tenga que reaccionar. Un cambio trivial de
  una propiedad no lleva evento.
- Se publican solos después de `SaveChanges` (`PublishDomainEventsInterceptor`), por la cola
  durable de Wolverine. El handler vive en Application (ver `application.md`).

## Errores y catálogo

`Error` **no lleva texto**: solo un `Code` estable, un `Type` y unos `Parameters` crudos. El texto
ES/EN vive aparte, en `{Entity}ErrorCatalog`.

```csharp
// CaseErrors.cs
public static class CaseErrors
{
    public static Error NotFound(Guid caseId) =>
        Error.NotFound("Cases.NotFound", new { caseId });

    public static Error InvalidStatusTransition(Guid caseId, CaseStatus from, CaseStatus to) =>
        Error.Problem("Cases.InvalidStatusTransition", new { caseId, from, to });

    public static readonly Error Closed = Error.Problem("Cases.Closed");
}

// CaseErrorCatalog.cs
public static class CaseErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries =
        new Dictionary<string, ErrorCatalogEntry>
        {
            ["Cases.NotFound"] = new(
                ErrorType.NotFound,
                "No se encontró el caso {caseId}",
                "Case {caseId} was not found"),
            ["Cases.InvalidStatusTransition"] = new(
                ErrorType.Problem,
                "El caso {caseId} no puede pasar de {from} a {to}",
                "Case {caseId} cannot move from {from} to {to}"),
            ["Cases.Closed"] = new(
                ErrorType.Problem,
                "El caso está cerrado",
                "The case is closed"),
        };
}
```

- **Código**: `{Módulo}.{Motivo}` en PascalCase (`Cases.NotFound`, `Evidences.UnsupportedFileType`).
  No depende del idioma y no cambia nunca: el frontend lo usa como clave.
- **Placeholders**: `{caseId}` en el catálogo debe coincidir **exactamente** con el nombre de la
  propiedad del objeto anónimo (`new { caseId }`). Las claves de `Parameters` **no** se pasan a
  snake_case al serializar, así que llegan tal cual.
- **Tipo**: el `ErrorType` del catálogo es el mismo que el del factory.
- **Registro**: cada catálogo nuevo se agrega a `Merge(...)` en
  `src/API/Evidentia.Api/Endpoints/ErrorCatalogEndpoint.cs`. Un código duplicado hace fallar el
  arranque, a propósito.
- Va un `*Errors.cs` por agregado, al lado de la entidad. Nunca hay una clase gigante con los
  errores de todo el sistema.
- Si el texto es externo y no tiene traducción (el mensaje de un motor), se pasa en `Parameters`
  y el catálogo usa el mismo template en ES y en EN.

### `ErrorType` → HTTP

| ErrorType | HTTP |
|---|---|
| `Validation`, `Problem` | 400 |
| `Unauthorized` | 401 |
| `Forbidden` | 403 |
| `NotFound` | 404 |
| `Conflict` | 409 |
| `Failure` | 500 |

## Enums

```csharp
public enum CaseStatus
{
    Draft,
    Collecting,
    Analyzing,
    Negotiating,
    Closed,
}
```

- Los nombres deben producir en snake_case los valores del contrato: `Negotiating` →
  `"negotiating"` y `PartyRole.Claimant` → `"claimant"`.
- En la base se guardan como **enum nativo de PostgreSQL** (ver `infrastructure.md`).

## Repositorios

```csharp
public interface ICaseRepository
{
    Task<Case?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Case @case);
}
```

- Solo exponen operaciones de agregado: `GetAsync`, `Insert`, `Remove` y `ExistsAsync`.
- No exponen `SaveChanges` (eso es del unit of work), ni `IQueryable`, ni búsquedas paginadas (eso
  lo hace una query con Dapper).

## Checklist de una entidad nueva

1. [ ] `sealed class` que hereda de `Entity`, con constructor privado y `private set`.
2. [ ] Factory `Create` (con `Result<T>` solo si puede fallar).
3. [ ] Métodos de comportamiento que devuelven `Result` cuando hay reglas.
4. [ ] La pareja `{Entity}Errors` + `{Entity}ErrorCatalog`, registrada en `ErrorCatalogEndpoint`.
5. [ ] Domain events solo para hechos que alguien consume.
6. [ ] `I{Entity}Repository`.

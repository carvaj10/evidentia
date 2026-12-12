---
name: add-entity
description: Agrega una entidad de dominio a un módulo del backend de Evidentia. Crea la entidad, la pareja de errores y catálogo ES/EN, los domain events, el repositorio, la configuración de EF Core (con enums nativos de PostgreSQL), el cableado del DbContext y la migración. Úsala cuando pidan agregar una entidad, un agregado, un modelo de dominio o una tabla.
argument-hint: <entidad, p. ej. "Evidence con nombre de archivo, tipo y estado, perteneciente a un Case">
---

# Agregar una entidad de dominio

La entidad se crea de punta a punta (Domain e Infrastructure) con las reglas de
`.claude/rules/domain.md` e `infrastructure.md`. Antes de empezar:

- **Contrato.** Si la entidad corresponde a un schema de `packages/contracts/` (`case`, `evidence`
  o `analysis`), sus campos y enums salen de ahí.
- **Módulo.** La entidad pertenece al módulo dueño de esos datos (ver la tabla de módulos en
  `architecture.md`). Una referencia a otro módulo es un `Guid` por valor, sin FK.

Si algo del pedido contradice el contrato, pregunta antes de inventar campos.

## 1. Entidad

`src/Modules/{Module}/Evidentia.Modules.{Module}.Domain/{Aggregate}/{Entity}.cs`

> Ejemplo **simplificado**. La entidad real (`Evidences.Domain/Evidences/Evidence.cs`) además
> guarda el hash, quién la subió y sus páginas (`OwnsMany`), y pasa por
> `uploaded` → `processing` → `processed` | `failed`.

```csharp
using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

public sealed class Evidence : Entity
{
    private Evidence()
    {
    }

    public Guid CaseId { get; private set; }               // Cases module, by value (no FK)
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string StoragePath { get; private set; } = string.Empty;
    public EvidenceStatus Status { get; private set; }

    public static Evidence Create(Guid caseId, string fileName, string contentType, long sizeBytes, string extension)
    {
        var evidence = new Evidence
        {
            CaseId = caseId,
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
            Status = EvidenceStatus.Uploaded,
        };

        // The path comes from the id, never from the user's file name.
        evidence.StoragePath = $"cases/{caseId:D}/evidences/{evidence.Id:D}{extension}";
        evidence.Raise(new EvidenceUploadedDomainEvent(evidence.Id, caseId));

        return evidence;
    }

    public Result MarkProcessed()
    {
        if (Status is not EvidenceStatus.Uploaded)
        {
            return Result.Failure(EvidenceErrors.NotPending(Id));
        }

        Status = EvidenceStatus.Processed;
        Raise(new EvidenceProcessedDomainEvent(Id, CaseId));

        return Result.Success();
    }
}
```

- Es `sealed` y hereda de `Entity`, que le da un `Id` (Guid v7, generado aquí), `CreatedAt`,
  `UpdatedAt` y `Raise`.
- Constructor privado sin parámetros, `private set` en las propiedades y los strings con
  `= string.Empty`.
- `Create` devuelve `Result<T>` **solo si puede fallar** por una regla de negocio.
- Usa métodos de comportamiento (`MarkProcessed`, `Close`), no setters. Una actualización que no
  cambia nada hace `return` sin escribir ni emitir eventos.
- ❌ Nunca asignes `CreatedAt` ni `UpdatedAt`.

## 2. Enum (si tiene estado)

```csharp
public enum EvidenceStatus
{
    Uploaded,
    Processed,
    Failed,
}
```

Los nombres deben producir en snake_case los valores del contrato.

## 3. Errores y catálogo

En la misma carpeta van `{Entity}Errors.cs` y `{Entity}ErrorCatalog.cs` (formato completo en
`domain.md`):

```csharp
public static class EvidenceErrors
{
    public static Error NotFound(Guid evidenceId) => Error.NotFound("Evidences.NotFound", new { evidenceId });
    public static Error NotPending(Guid evidenceId) => Error.Conflict("Evidences.NotPending", new { evidenceId });
}

public static class EvidenceErrorCatalog
{
    public static readonly IReadOnlyDictionary<string, ErrorCatalogEntry> Entries =
        new Dictionary<string, ErrorCatalogEntry>
        {
            ["Evidences.NotFound"] = new(ErrorType.NotFound,
                "No se encontró la evidencia {evidenceId}", "Evidence {evidenceId} was not found"),
            ["Evidences.NotPending"] = new(ErrorType.Conflict,
                "La evidencia {evidenceId} ya fue procesada", "Evidence {evidenceId} was already processed"),
        };
}
```

**Registra el catálogo** en `src/API/Evidentia.Api/Endpoints/ErrorCatalogEndpoint.cs`, agregando
`EvidenceErrorCatalog.Entries` al `Merge(...)`.

## 4. Domain events (solo los que alguien consume)

```csharp
public sealed class EvidenceUploadedDomainEvent(Guid evidenceId, Guid caseId) : DomainEvent
{
    public Guid EvidenceId { get; init; } = evidenceId;
    public Guid CaseId { get; init; } = caseId;
}
```

Si el evento debe llegar al frontend, sigue la skill `add-realtime-event`.

## 5. Repositorio

Interfaz en Domain y la implementación `internal sealed` en
`Infrastructure/{Aggregate}/{Entity}Repository.cs`:

```csharp
public interface IEvidenceRepository
{
    Task<Evidence?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Evidence evidence);
}

internal sealed class EvidenceRepository(EvidencesDbContext context) : IEvidenceRepository
{
    public Task<Evidence?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Evidences.SingleOrDefaultAsync(e => e.Id == id, cancellationToken);

    public void Insert(Evidence evidence) => context.Evidences.Add(evidence);
}
```

## 6. Configuración de EF

`Infrastructure/{Aggregate}/{Entity}Configuration.cs`:

```csharp
internal sealed class EvidenceConfiguration : IEntityTypeConfiguration<Evidence>
{
    public void Configure(EntityTypeBuilder<Evidence> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.FileName).HasMaxLength(255).IsRequired();
        builder.Property(e => e.ContentType).HasMaxLength(100).IsRequired();
        builder.Property(e => e.StoragePath).HasMaxLength(500).IsRequired();
        builder.HasIndex(e => e.CaseId);       // id from another module: index, no FK
    }
}
```

## 7. DbContext y registro

En `Database/{Module}DbContext.cs`:

```csharp
internal DbSet<Evidence> Evidences { get; set; }

// OnModelCreating, one line per entity:
modelBuilder.ApplyConfiguration(new EvidenceConfiguration());
```

En `{Module}Module.cs`, registra el repositorio y mapea los enums nativos, **con el schema**:

```csharp
services.AddModuleDbContext<EvidencesDbContext>(connectionString, Schemas.Evidences, npgsql =>
    npgsql.MapEnum<EvidenceStatus>("evidence_status", Schemas.Evidences));

services.AddScoped<IEvidenceRepository, EvidenceRepository>();
```

Copia el mismo `MapEnum` en `Design/{Module}DbContextFactory.cs`: sin él, la migración no crea el
tipo.

## 8. Migración

Desde `apps/backend`:

```bash
dotnet tool restore
dotnet ef migrations add AddEvidence \
    --project src/Modules/Evidences/Evidentia.Modules.Evidences.Infrastructure \
    --startup-project src/API/Evidentia.Api \
    --context EvidencesDbContext
```

Revisa el archivo generado: el schema correcto, el tipo enum creado y nada inesperado. La API la
aplica al arrancar.

## 9. Verificar

- `dotnet build Evidentia.slnx`, con 0 warnings.
- Unitarias del dominio (skill `add-tests`): `Create`, cada método de comportamiento y sus fallos.
- Integración (skill `add-integration-tests`): que la entidad se guarda y se lee con el enum
  nativo, y que se respetan los índices únicos.
- Si además piden casos de uso, sigue con `add-feature`.

## Reglas

- Domain solo referencia `Evidentia.Common.Domain`.
- El repositorio es la única línea de DI manual. Los handlers, validators y endpoints se
  descubren solos.
- No hay ArchitectureTests: revisa a mano los límites de capas y de módulos (`architecture.md`).

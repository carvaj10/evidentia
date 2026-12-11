---
paths:
  - "src/**/*.cs"
  - "src/**/*.csproj"
  - "src/API/Evidentia.Api/modules.*.json"
  - "Evidentia.slnx"
---

# Arquitectura

## Monolito modular sobre una sola base de datos

Cada módulo de negocio es autónomo, pero todos corren en el mismo proceso y comparten una
**única base PostgreSQL**. Cada módulo tiene su propio schema.

> **Sin multitenancy, por decisión.** Evidentia no tiene tenants. No hay columna
> `TenantId`/`tenant_id`, ni base de datos por cliente, ni resolución de tenant por request
> (Finbuckle o similar). Si algún día hace falta aislar datos por organización, es una decisión de
> arquitectura que se discute antes de escribir código, no un filtro que se agrega en un handler.

## Módulos

| Módulo | Schema | Responsabilidad | Contratos |
|---|---|---|---|
| **Identity** | `identity` | Usuarios: inicio de sesión con Google, sesión por cookie y rol (`client` o `team`). Ver `auth.md` | — |
| **Cases** | `cases` | Casos de disputa: datos, partes y estado (`draft` → `collecting` → `analyzing` → `negotiating` → `closed`) | `case.schema.json` |
| **Evidences** | `evidences` | Subida y almacenamiento de archivos, y extracción con `document-engine` | `evidence.schema.json` |
| **Analyses** | `analyses` | Orquestación del `ai-engine` y resultados del análisis | `analysis.schema.json` |
| **Reports** | `reports` | Generación y descarga del informe final | — |

El tiempo real (`event.schema.json`) es transversal y vive en `Common` (ver `realtime.md`). También
lo son `ICurrentUser` (quién hace la petición) e `ICaseAccessChecker` (si puede ver un caso), en
`Common.Application`; el segundo lo implementa Cases.

## Capas de un módulo

```
Evidentia.Modules.{Module}.Domain          ← entidades, errores, domain events, I{Entity}Repository
Evidentia.Modules.{Module}.Application     ← commands, queries, handlers, validators, I{Module}UnitOfWork
Evidentia.Modules.{Module}.Infrastructure  ← DbContext, repositorios, clientes HTTP, {Module}Module.cs
Evidentia.Modules.{Module}.Presentation    ← endpoints (IEndpoint), Tags
Evidentia.Modules.{Module}.PublicApi       ← lo único que otro módulo puede referenciar
```

### Dependencias permitidas (ya configuradas en los `.csproj`)

```
Domain          → Common.Domain
Application     → Domain, su propio PublicApi, Common.Application
                  (+ el PublicApi de OTRO módulo si lo consulta de forma síncrona)
Infrastructure  → Application, Presentation, Common.Infrastructure
Presentation    → Application, Common.Presentation
PublicApi       → Common.Application
Evidentia.Api   → Infrastructure de cada módulo, Common.Infrastructure, Common.Presentation
```

### Prohibido

- ❌ Que Domain dependa de Application, de EF Core o de ASP.NET.
- ❌ Que Application dependa de Infrastructure (Application define las interfaces e Infrastructure
  las implementa).
- ❌ Que un módulo referencie el Domain, el Application o el Infrastructure de **otro** módulo.
  Solo puede referenciar su `PublicApi`.
- ❌ Una FK de base de datos entre schemas de módulos distintos. Una evidencia guarda `CaseId` como
  `Guid` por valor, sin constraint hacia `cases.cases`.
- ❌ Que un handler de un módulo lea con Dapper las tablas de otro schema.

No hay un proyecto de ArchitectureTests: estos límites se revisan a mano (skill `ca-review`).

## Comunicación entre módulos

1. **Integration events (asíncrono, la opción por defecto).** El módulo dueño publica con
   `IEventBus.PublishAsync`, y Wolverine lo entrega por una cola local durable. El evento se define
   en el `PublicApi` del módulo que lo publica. Ejemplo: Evidences publica
   `EvidenceProcessedIntegrationEvent` y Analyses marca como desactualizados (`stale`) los análisis
   del caso.
2. **Interfaz en `PublicApi` (síncrono, solo para lecturas que no pueden esperar).** Por ejemplo,
   `ICasesApi.GetAsync(caseId)` e `IEvidencesApi.GetProcessedAsync(caseId)`, que Analyses usa
   para armar lo que envía al ai-engine, o `IAnalysesApi.IsAnalyzingAsync(caseId)`, que Evidences
   consulta antes de borrar una evidencia.
   - La interfaz y sus records están en el `PublicApi` del módulo dueño.
   - La implementación es `internal`, con Dapper, en su Infrastructure (`PublicApi/`), y se
     registra en `{Module}Module`.
   - Expone lo mínimo, nunca la entidad: los enums viajan como el valor del contrato (`"pdf"`).
   - No comprueba acceso: quien la llama ya lo hizo (`ICaseAccessChecker`) o corre en segundo
     plano.

```csharp
// src/Modules/Cases/Evidentia.Modules.Cases.PublicApi/ICasesApi.cs
public interface ICasesApi
{
    Task<CaseSnapshot?> GetAsync(Guid caseId, CancellationToken cancellationToken = default);
}
```

## Contratos (`packages/contracts`)

- Los `*Response` que sirven un recurso de contrato coinciden campo a campo con su schema. La
  serialización snake_case hace el resto: `CaseId` se envía como `case_id`.
- Los valores de enums también salen en snake_case (`CaseStatus.Negotiating` → `"negotiating"`).
  Los nombres de los miembros del enum C# deben producir exactamente los valores del schema.
- Un campo nuevo en un Response que forma parte del contrato **es un cambio de contrato**: el
  schema se actualiza primero, en su propio PR.

## Registro de módulos

Cada módulo se registra en `Program.cs` con su extensión, `builder.Services.Add{Module}Module(...)`.
Su configuración vive en `src/API/Evidentia.Api/modules.{module}.json`, y las variables de entorno
la sobrescriben (`Evidences__DocumentEngine__BaseUrl=http://document-engine:8002`).

### Checklist para un módulo nuevo

1. [ ] Crear los proyectos Domain, Application, Infrastructure, Presentation y PublicApi. Copiar
       los `.csproj` de un módulo existente, incluidos los `InternalsVisibleTo`.
2. [ ] Agregarlos a `Evidentia.slnx`, y el Infrastructure a `Evidentia.Api.csproj`.
3. [ ] En Application: crear `AssemblyReference.cs` y `Abstractions/Data/I{Module}UnitOfWork.cs`.
4. [ ] En Infrastructure:
       - `Database/Schemas.cs`, `Database/{Module}DbContext.cs` y
         `Design/{Module}DbContextFactory.cs`.
       - `{Module}Module.cs` con `AddModuleDbContext` y el registro del unit of work.
5. [ ] En Presentation: crear `AssemblyReference.cs` y `Tags.cs`.
6. [ ] En `Program.cs`:
       - el nombre en `AddModuleConfiguration([...])`;
       - el assembly de Application en `moduleAssemblies`;
       - la llamada `Add{Module}Module`.
7. [ ] Crear `modules.{module}.json` (copiado al output en el `.csproj` del API).
8. [ ] Agregar el DbContext a `Extensions/MigrationExtensions.cs`.
9. [ ] Agregar los catálogos de errores a `Endpoints/ErrorCatalogEndpoint.cs`.
10. [ ] Agregar los proyectos de pruebas unitarias (`tests/Evidentia.Modules.{Module}.UnitTests`) a
        `Evidentia.slnx`.

## Reglas de diseño

1. Un módulo es un bounded context.
2. Se prefieren los eventos a las llamadas directas entre módulos.
3. Cada módulo gestiona su persistencia (su schema y sus migraciones).
4. Los módulos solo comparten DTOs del PublicApi e ids por valor.
5. El tiempo real, la caché, el storage y la mensajería son transversales: viven en `Common` y se
   consumen por interfaz.

---
name: ca-review
description: Revisa los cambios pendientes del backend de Evidentia contra sus convenciones reales. Cubre los límites de capas y de módulos, el manejo de errores con Result y catálogo, la estructura de los slices, la validación, los endpoints, el tiempo real, los contratos, la seguridad y la cobertura de pruebas. Úsala cuando pidan revisar cambios, comprobar convenciones o auditar una funcionalidad antes del commit.
argument-hint: "[opcional: archivos o funcionalidad a revisar; por defecto, el diff de trabajo]"
---

# Revisión de convenciones

Revisa el alcance indicado (por defecto, `git diff` más los archivos sin seguimiento bajo
`apps/backend`) contra las reglas de `.claude/rules/`, no contra una plantilla genérica.

- Reporta los hallazgos con `archivo:línea`, ordenados por severidad.
- **No arregles nada** salvo que te lo pidan.

## Checklist

### Límites de capas y módulos (bloqueantes)

- Domain solo usa `Evidentia.Common.Domain`: nada de EF Core, ASP.NET ni Application.
- Application usa su Domain, su PublicApi y `Common.Application`. Si consulta otro módulo de forma
  síncrona, solo usa el **PublicApi** de ese módulo.
- Ningún `<ProjectReference>` ni `using` apunta al Domain, Application o Infrastructure de otro
  módulo.
- No hay FK entre schemas, ni SQL que lea tablas de otro módulo.
- No hay TenantId, ni resolución de tenant, ni nada que reintroduzca multitenancy: es una decisión
  de arquitectura.
- La persistencia vive en `IEntityTypeConfiguration<>`, sin Data Annotations en el dominio.
- Los endpoints no tienen lógica: solo mapean el request y hacen `result.Match(...)`.

### Contratos (bloqueantes)

- Un Response o evento que sirve un recurso de `packages/contracts/` coincide con su schema.
- Un campo nuevo o un tipo de evento nuevo **sin** el cambio del schema correspondiente es un
  bloqueante: es un cambio de contrato y va en su propio PR.
- Los enums C# producen en snake_case los valores del contrato.

### Estructura de los slices

- Hay una carpeta por caso de uso, con el endpoint en `Presentation/{Aggregate}/{UseCase}.cs`.
- Los nombres siguen la tabla de `general.md`.
- **Los handlers son `public sealed`.** Esto incluye los domain event, integration event y message
  handlers. Un `internal` es un bloqueante, porque falla en runtime.
- Los validators y los endpoints son `internal sealed`.
- Los commands usan repositorios y **`I{Module}UnitOfWork`**. Un `IUnitOfWork` a secas es un
  bloqueante (ver `patterns.md`).
- Las queries usan Dapper con el schema calificado, `nameof()` y `CommandDefinition` con el token.
  Una query con DbContext o un command con SQL crudo es una violación.
- Cada slice tiene su propio Response, y nunca se devuelven entidades.
- Un repositorio nuevo está registrado en `{Module}Module`.

### Errores

- Los fallos esperados devuelven `Result`: sin excepciones para el control de flujo y sin
  `try/catch` alrededor de reglas de negocio.
- Los errores salen de `{Entity}Errors`, con código `{Módulo}.{Motivo}` y el `ErrorType` correcto.
- Un `Error` no lleva texto. Su entrada ES/EN está en `{Entity}ErrorCatalog`, con placeholders
  iguales a los nombres de los `Parameters`.
- El catálogo **está registrado** en `ErrorCatalogEndpoint`. Un código sin entrada es un
  bloqueante: el frontend no puede mostrarlo.

### Autenticación y acceso (bloqueantes, ver `auth.md`)

- Ningún endpoint nuevo lleva `.AllowAnonymous()` sin un comentario que justifique por qué es
  público.
- Lo del equipo usa `.RequireAuthorization(AuthorizationPolicies.Team)`. No se autoriza leyendo
  `users.role`.
- Ningún command, request o ruta recibe el id del usuario que actúa: sale de `ICurrentUser`.
- Toda query de casos filtra con `CaseAccessSql.VisibleToUser`. Todo command o módulo que toca un
  caso comprueba el acceso (`Case.CanBeSeenBy` o `ICaseAccessChecker`).
- Un caso sin acceso responde 404 (`Cases.NotFound`), no 403.
- Los correos se comparan normalizados (`EmailAddress.Normalize`).
- `Identity:DevSignIn:Enabled` no aparece activado en ninguna configuración versionada.

### Validación y entrada

- Cada command con entrada tiene un validator con `ValidationCodes` y `.WithState(_ => new { field = "snake_case", ... })`.
- No hay `.WithMessage(...)`.
- Las subidas de archivos validan el tamaño y el tipo, usan `.DisableAntiforgery()` y un límite de
  tamaño propio, y **nunca** usan el nombre del usuario como ruta en disco.
- No hay `DateTime.UtcNow` en Application: se usa `IDateTimeProvider`.

### Tiempo real y segundo plano

- Los eventos se emiten con `ICaseEventPublisher` **después del commit** (domain event handler o
  message handler). Nunca desde un endpoint, el hub o antes de `SaveChangesAsync`.
- El tipo sale de `CaseEventTypes`, y el payload es pequeño y sin datos sensibles.
- Las llamadas a `ai-engine` o `document-engine` no bloquean el request HTTP: van por
  `IMessageScheduler`.
- Los handlers en cola son idempotentes.
- Una excepción que deba reintentarse no hereda de `InvalidOperationException`.

### Infraestructura

- Los enums nativos están mapeados **con el schema**, en `{Module}Module` **y** en la design-time
  factory.
- Un DbContext nuevo está en `MigrationExtensions`, y un catálogo nuevo en `ErrorCatalogEndpoint`.
- La caché usa claves `{module}:{entity}:{id}`, y cada command que cambia el dato la invalida.
- No hay secretos en `appsettings.json`, `modules.*.json` ni en el código. Ningún
  `appsettings.{Entorno}.json` entra al commit (están en `.gitignore`), y todo campo nuevo aparece
  en `appsettings.json` o en su `modules.*.json`.
- No se loguean contenidos de evidencias ni campos sensibles.
- Los paquetes nuevos están en `Directory.Packages.props`, sin versión en el `.csproj` y sin
  suprimir NuGetAudit.

### Pruebas (`testing.md`)

- **Unitarias**: los commands, validators y métodos de dominio nuevos o cambiados tienen tests de
  cada fallo y del camino feliz, con `Received` y `DidNotReceive`.
- **Integración** en `tests/Evidentia.IntegrationTests/{Module}/`:
  - **cada query Dapper nueva o cambiada**, que es obligatorio;
  - la persistencia de los commands nuevos;
  - las migraciones;
  - un camino feliz HTTP por endpoint nuevo, más 401 sin sesión y 404/403 con otro usuario;
  - el hub, si cambia.
- Son huecos de pruebas: SQLite o InMemory, un `DbConnection` falso, Testcontainers en un
  unitario, mocks en integración, un segundo proyecto o colección de integración, o aserciones
  sobre el estado global.

## Formato de salida

Agrupa los hallazgos en tres secciones:

- **Bloqueantes**: límites, contratos, handlers `internal`, `IUnitOfWork` genérico, excepciones
  para fallos esperados, texto en errores, catálogo sin registrar, secretos, acceso a casos sin
  filtrar, endpoints públicos sin justificar.
- **Violaciones de convención**: nombres, estructura, validación o documentación de endpoints.
- **Huecos de pruebas**.

Para cada hallazgo indica `archivo:línea`, qué está mal y la corrección en una línea. Cierra con un
veredicto: listo para commit, o qué debe cambiar antes. Si todo pasa, dilo y ejecuta
`dotnet build Evidentia.slnx` y `dotnet test Evidentia.slnx` para confirmarlo.

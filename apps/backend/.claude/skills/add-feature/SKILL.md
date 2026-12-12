---
name: add-feature
description: Crea un caso de uso completo (vertical slice) en un módulo del backend de Evidentia (Cases, Evidences, Analyses, Reports). Genera el command o la query, el handler sobre Wolverine, el validator de FluentValidation, el endpoint Minimal API y sus pruebas (unitarias con mocks y de integración con Testcontainers). Úsala cuando pidan agregar una funcionalidad, un caso de uso, un command, una query o un endpoint.
argument-hint: <descripción, p. ej. "cerrar un caso" o "listar las evidencias de un caso">
---

# Agregar un caso de uso (vertical slice)

Construye el caso de uso con las convenciones **reales** de este repo, descritas en
`.claude/rules/`. Aquí no hay MediatR, ni MassTransit, ni `IApplicationDbContext`, ni
`SharedKernel`, ni multitenancy. Si recuerdas una plantilla genérica de Clean Architecture,
ignórala.

## Flujo

1. **Clasifica.** Si cambia estado, es un **command**; si solo lee, es una **query**. Los nombres
   son verbo + entidad: `CloseCaseCommand`, `GetCaseEvidencesQuery`.
2. **Revisa el dominio.** Si faltan la entidad o la pareja `{Entity}Errors`/`{Entity}ErrorCatalog`,
   créalas primero con la skill `add-entity`.
3. **Revisa el contrato.** Si el Response sirve un recurso de `packages/contracts/`, debe coincidir
   campo a campo con su schema (en snake_case). Si falta un campo en el contrato, **para y
   avisa**: es un cambio de contrato y va en su propio PR.
4. **Crea el slice de Application** en
   `src/Modules/{Module}/Evidentia.Modules.{Module}.Application/{Aggregate}/{UseCase}/`. Plantillas:
   - [references/command-slice.md](references/command-slice.md)
   - [references/query-slice.md](references/query-slice.md)
5. **Crea el endpoint** en
   `src/Modules/{Module}/Evidentia.Modules.{Module}.Presentation/{Aggregate}/{UseCase}.cs`.
   Plantilla: [references/endpoint.md](references/endpoint.md).
6. **Si el caso de uso debe avisar al frontend**, emite el evento desde un domain event handler
   (skill `add-realtime-event`).
7. **Si llama a un motor** (`document-engine`, `ai-engine`) o tarda más de un par de segundos,
   encola un mensaje con `IMessageScheduler` y haz el trabajo en su handler. Ver la sección
   "Trabajo en segundo plano" de `application.md`.
8. **Escribe los dos tipos de pruebas** (`.claude/rules/testing.md`):
   - **unitarias**: el handler con los mocks, el validator y el dominio nuevo. Plantilla:
     [references/tests.md](references/tests.md);
   - **integración**: el estado persistido del command, el SQL de la query y el endpoint por
     HTTP. Skill: `add-integration-tests`.
9. **Verifica**: `dotnet build Evidentia.slnx`, que debe dar 0 warnings, y `dotnet test` de lo
   tocado.

## Convenciones que no se negocian

- **Una carpeta por caso de uso**, con todos sus archivos de Application.
- **Los handlers son `public sealed class`**, con constructor primario. Wolverine exige que sean
  públicos: si es `internal`, falla en runtime y no al compilar. Los validators y los endpoints son
  `internal sealed`.
- **No se registra nada a mano.** Los handlers los descubre Wolverine, los validators
  `AddApplication` y los endpoints `AddEndpoints`. No toques `Program.cs` ni `{Module}Module.cs`
  para un slice. La excepción es un repositorio nuevo, que sí se registra.
- **Se devuelve `Result`, nunca se lanza una excepción** para un fallo esperado. El error sale de
  `{Entity}Errors` y no lleva texto.
- **Validación**: un `{Command}Validator` con `ValidationCodes` y
  `.WithState(_ => new { field = "snake_case_name", ... })`. Nunca `.WithMessage`.
- **Datos**:
  - los commands usan los repositorios del módulo y su `I{Module}UnitOfWork`;
  - las queries usan Dapper (`IDbConnectionFactory`), con SQL snake_case calificado por schema y
    alias con `nameof()`.
- **Endpoint**:
  - la ruta va sin `/api`;
  - convierte con `result.Match(..., ApiResults.Problem)`;
  - la documentación se encadena completa (`WithName`, `WithSummary`, `WithDescription`,
    `Produces`, `WithStandardProblemResponses()` y `WithTags`).
- **Hora**: `IDateTimeProvider`. **Archivos**: `IFileStorage`. **Caché**: `ICacheService`, con
  invalidación en los commands.
- **Otro módulo**: solo a través de su `PublicApi` o de integration events.

## Nombres

| Artefacto | Patrón | Ejemplo |
|---|---|---|
| Command | `{Verbo}{Entidad}Command` | `CloseCaseCommand` |
| Query | `Get{X}Query` | `GetCaseEvidencesQuery` |
| Handler | `{Command/Query}Handler` | `CloseCaseCommandHandler` |
| Validator | `{Command}Validator` | `CloseCaseCommandValidator` |
| Response | `{X}Response` | `CaseEvidenceResponse` |
| Request (endpoint) | `{Verbo}{Entidad}Request` | `CreateCaseRequest` |
| Endpoint | `{UseCase}.cs` / `internal sealed class {UseCase} : IEndpoint` | `Cases/CloseCase.cs` |
| Mensaje en segundo plano | `{Verbo}{Cosa}` (record) | `ExtractEvidence`, `ContinueAnalysisRun` |
| Unitaria del handler | `{Handler}Tests` | `CloseCaseCommandHandlerTests` |
| Unitaria del validator | `{Command}ValidatorTests` | `CloseCaseCommandValidatorTests` |
| Integración | `{UseCase}{CommandTests\|QueryTests\|EndpointTests}` | `CloseCaseCommandTests` |

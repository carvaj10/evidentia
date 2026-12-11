---
paths:
  - "tests/**/*"
  - "src/**/*.cs"
---

# Pruebas

El proyecto tiene **dos tipos de pruebas, y solo dos**:

| | 1. Unitarias (con mocks) | 2. De integración (Testcontainers) |
|---|---|---|
| Proyecto | `tests/Evidentia.Modules.{Module}.UnitTests` (uno por módulo) y `tests/Evidentia.Common.UnitTests` | `tests/Evidentia.IntegrationTests` (**uno solo**, con una carpeta por módulo) |
| Base de datos | **ninguna** | **PostgreSQL real** (`postgres:16-alpine`) y Redis (`redis:7-alpine`) en contenedores |
| Dependencias | todas mockeadas con NSubstitute | reales: la API completa (`WebApplicationFactory<Program>`), con Wolverine y SignalR |
| Qué prueban | la **lógica**: cada `Result.Failure`, el camino feliz y qué se llamó | que **funciona de verdad**: SQL, mapeos de EF, migraciones, endpoints, eventos en tiempo real |
| Docker | no | sí |
| Skill | `add-tests` | `add-integration-tests` |

## Qué va en cada uno

| Qué se prueba | Unitaria | Integración |
|---|---|---|
| Entidades y reglas del dominio | ✅ | — |
| Validators (`TestValidate`) | ✅ | — |
| Command handlers | ✅ cada rama, con los repositorios y el `I{Module}UnitOfWork` mockeados | ✅ que el estado queda guardado y que se cumplen las restricciones (único, FK) |
| Query handlers (Dapper) | ❌ el SQL no se mockea | ✅ **obligatorio** |
| Migraciones, índices y enums nativos | — | ✅ |
| Handlers que llaman a motores, `ICaseEventPublisher` o `IEventBus` | ✅ con el cliente o el publisher mockeado | ✅ de punta a punta cuando aporta |
| Endpoints (ruta, snake_case, ProblemDetails, subida de archivos) | — | ✅ |
| Hub SignalR | — | ✅ |
| `Common` (Result, Error, Sender, storage, redactor) | ✅ en `Evidentia.Common.UnitTests` | ✅ health, catálogo y hub |
| Correo, SMS y S3 (AWS) | ✅ con los clientes del SDK mockeados | ❌ nunca contra AWS |
| Autenticación, roles y acceso a casos | ✅ validador de Google, roles, `Case.CanBeSeenBy` | ✅ cookie, 401/403/404, CSRF, hub |

## Prohibido

- ❌ SQLite en memoria, el proveedor EF Core InMemory o un `DbConnection` falso, en cualquiera de
  los dos tipos.
- ❌ `WebApplicationFactory` o Testcontainers dentro de un `*.UnitTests`, y NSubstitute dentro de
  `Evidentia.IntegrationTests`.
- ❌ Un proyecto de integración por módulo o una segunda `[CollectionDefinition]`. Cada uno
  volvería a levantar los contenedores, la API y las migraciones.
- ❌ Reemplazar servicios registrados en la factory para que un test pase. Si algo parece necesitar
  un stub, primero hay que preguntarlo.
- ❌ Llamar a los motores reales (`ai-engine`, `document-engine`) o a Claude desde un test. Se
  simulan con un contenedor WireMock (`EngineSimulator`, ver abajo).

## 1. Unitarias

- Se usan xUnit, Shouldly y NSubstitute. El handler se construye con `new(...)` pasando los mocks.
- Hay un test por cada `Result.Failure` y uno por el camino feliz. En el camino feliz se verifica
  lo que se hizo (`Received(1).Insert(Arg.Is<Case>(...))` y `SaveChangesAsync`). En los fallos se
  verifica que **no** se guardó (`DidNotReceive()`).
- El proyecto del módulo, `tests/Evidentia.Modules.{Module}.UnitTests`, se crea con la primera
  lógica que se prueba. El nombre es fijo: los `InternalsVisibleTo` de Application e
  Infrastructure ya apuntan a él. Copia el `.csproj` de `Evidentia.Common.UnitTests`, referencia
  el Application del módulo y agrégalo a `Evidentia.slnx`.

## 2. Integración

- Se reutiliza **siempre** `tests/Evidentia.IntegrationTests/Infrastructure/`:
  - `EvidentiaApiFactory`: contenedores, configuración (`UseSetting`) y entorno `Testing`.
    `UseSetting` llega a la API como argumento de línea de comandos, así que le gana a
    `appsettings*.json` y a `modules.*.json`. Apaga `ExtractOnUpload`: una subida se queda en
    `uploaded` hasta que la prueba pida la extracción.
  - `EngineSimulator` (`Factory.Engines`): los motores simulados. Es un contenedor
    `wiremock/wiremock` que la factory levanta junto a PostgreSQL y Redis, y al que apunta
    `Evidences:DocumentEngine:BaseUrl` (`/document-engine/`) y `Analyses:AiEngine:BaseUrl`
    (`/ai-engine/`).
    - `StubPostAsync(path, requestMatch, status, responseBody)` registra una respuesta. Los
      objetos se escriben en PascalCase y viajan en snake_case, como el contrato.
    - Los stubs duran toda la corrida y los comparten todas las pruebas: haz que coincidan con
      ids que creó la propia prueba (`new { EvidenceId = evidenceId }`).
    - Una petición que ningún stub reconoce recibe 404, que el cliente trata como motor no
      disponible (sin reintentos, así que la prueba es rápida).
    - Las plantillas son `Evidences/EvidenceExtractionTests.cs` (document-engine) y
      `Analyses/CaseAnalysisTests.cs` (ai-engine, con la corrida completa y sus eventos).
  - `IntegrationTestBase`:
    - `SignInAsync(email?)` → `TestSession` (usuario con sesión; su `Client` lleva cookie y cabecera);
    - `SendAsync`/`QueryAsync` con el `TestSession` opcional (ejecutan como ese usuario);
    - `QueryDbAsync<TDbContext, T>`;
    - `CreateClient()` (anónimo, con `X-Evidentia-Client`) y `CreateClientWithoutClientHeader()`;
    - `NewEmail()` para usuarios únicos por test.
  - `IntegrationCollection`.
  - `CreateHubConnection(route, session)` para SignalR.
  - `ProblemDetailsAssertions.ShouldBeProblemAsync(status, code)` para los errores.
- Las carpetas siguen al código: `{Module}/{Aggregate}/{UseCase}/`. Lo transversal va en `Host/` y
  `Realtime/`.
- La base es **compartida** por todos los tests: cada test crea sus propios datos y afirma solo
  sobre ellos. Nunca cuenta filas de una tabla ni asume "el único caso".
- Cada test usa **sus propios usuarios** (`SignInAsync()` sin correo crea uno nuevo).
  `EvidentiaApiFactory.TeamEmail` es el único correo compartido: entra con el rol `team`.
- Endpoints privados: prueba sin sesión (401), con otro usuario (404 o 403) y el caso feliz.
- Para iterar en un módulo:
  `dotnet test tests/Evidentia.IntegrationTests --filter "FullyQualifiedName~Evidentia.IntegrationTests.Cases"`.

## Convenciones comunes

- Cada test lleva los comentarios `// Arrange`, `// Act` y `// Assert`.
- Nombres de método: `{Método}_Should_{Resultado}_When{Condición}`. Por ejemplo,
  `Handle_Should_ReturnNotFound_WhenCaseDoesNotExist`.
- Los errores se comparan por valor: `result.Error.ShouldBe(CaseErrors.NotFound(id))`. Las
  validaciones se comparan por `ValidationCodes.X`, nunca por texto.
- `[Theory]` para la matriz de campos o reglas.
- El estilo de `src` también aplica a los tests, aunque `tests/Directory.Build.props` relaja los
  analizadores.

## Ejecutar

```bash
dotnet test Evidentia.slnx                                  # todo (necesita Docker)
dotnet test tests/Evidentia.Common.UnitTests                # solo unitarias, sin Docker
```

- La CI (`.github/workflows/ci.yml`, job `backend`) ejecuta el build y `dotnet test` de la
  solución completa.
- Si el pull de una imagen falla con `authentication required`, Docker tiene credenciales viejas de
  Docker Hub. Haz `docker login`, o ejecuta con `DOCKER_CONFIG` apuntando a un directorio vacío
  para que el pull sea anónimo.
- Un test que tarda unos 5 s o más suele esconder un handler que lanza una excepción y se reintenta
  (`RetryWithCooldown` empieza en 5 s). Busca la causa antes de subir un timeout.

---
name: add-integration-tests
description: Genera o amplía pruebas de integración del backend de Evidentia. Usan la API real (WebApplicationFactory<Program>) contra PostgreSQL y Redis en Testcontainers, con Wolverine y SignalR. Úsala cuando pidan pruebas de integración, HTTP, end-to-end, de SQL o Dapper, de migraciones, de persistencia o del hub de tiempo real.
argument-hint: <módulo y caso de uso o endpoint, p. ej. "Cases GetCases" o "Evidences UploadEvidence">
---

# Agregar pruebas de integración

Todas las pruebas de integración viven en **un solo proyecto**, `tests/Evidentia.IntegrationTests`,
con una carpeta por módulo. Levanta la API real (todos los módulos, Wolverine, SignalR y el
backplane Redis) contra PostgreSQL y Redis desechables, **una sola vez para toda la suite**.

Es uno de los dos tipos de pruebas (`.claude/rules/testing.md`). Aquí va todo lo que necesita lo
real:

- el SQL y Dapper, que **solo** se prueba aquí;
- la persistencia y las restricciones;
- las migraciones y los enums nativos;
- los endpoints (snake_case, Problem Details y subida de archivos);
- el hub SignalR.

## Infraestructura compartida (reutilízala siempre)

| Archivo | Qué da |
|---|---|
| `Infrastructure/EvidentiaApiFactory.cs` | `WebApplicationFactory<Program>` + `IAsyncLifetime`. Levanta `postgres:16-alpine`, `redis:7-alpine` y los motores simulados, pasa la configuración con `UseSetting`, usa el entorno `Testing` y un storage temporal. Expone `CreateHubConnection(route)` y `Engines` |
| `Infrastructure/EngineSimulator.cs` | `document-engine` y `ai-engine` simulados con un contenedor `wiremock/wiremock`. `Factory.Engines.StubPostAsync(path, requestMatch, status, body)`; el stub debe coincidir con ids del propio test. Sin stub, el motor responde 404 |
| `Infrastructure/IntegrationTestBase.cs` | `SendAsync` y `QueryAsync` (por `ISender`, con validación), `QueryDbAsync<TDbContext, T>` y `CreateClient()` |
| `Infrastructure/IntegrationCollection.cs` | La **única** colección, que comparte la factory entre todas las clases |

No crees otra factory, no levantes tus propios contenedores y no reemplaces servicios registrados.
Si hace falta algo nuevo, amplía estos archivos.

## Estructura

- Carpetas `{Module}/{Aggregate}/{UseCase}/`, reflejando el código. Lo transversal va en `Host/`
  (health, catálogo) y `Realtime/` (hub).
- El namespace sigue la carpeta: `Evidentia.IntegrationTests.Cases.Cases.CreateCase`.
- Cada clase lleva `public sealed class XTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)`.
  La colección ya la aporta la base.
- Los datos reutilizables van en `{Module}/{Module}TestData.cs`, por ejemplo
  `CaseTestData.NewCreateCaseCommand()` o `CreateCaseAsync()`.

## Flujo

1. **Analiza el slice**: command o query, handler, validator, endpoint, errores, eventos, las tablas
   que toca y el SQL.
2. **Propón los casos y espera la confirmación** del usuario antes de escribir.
3. **Reutiliza o crea helpers** en `{Module}TestData`.
4. **Escribe los tests** (convenciones abajo).
5. **Ejecuta** el módulo mientras iteras:
   `dotnet test tests/Evidentia.IntegrationTests --filter "FullyQualifiedName~Evidentia.IntegrationTests.{Module}"`.
   Después, **la suite completa dos veces seguidas**: la base es compartida, y una segunda corrida
   verde demuestra que no hay dependencias ocultas de orden o de estado.

## Nivel de aplicación o HTTP

- **`SendAsync` / `QueryAsync`** es lo normal para probar comportamiento: errores de dominio,
  estado persistido y validación (`Sender` valida y luego invoca).
- **HTTP** (`CreateClient()`): un camino feliz por endpoint, más lo que solo HTTP demuestra:
  - la ruta bajo `/api`;
  - el JSON en snake_case, de entrada y de salida;
  - el código de estado y `ApiResults.Problem` (`title` igual al código, y `errors[]`);
  - el multipart en las subidas.
  No repitas por HTTP cada caso de validación.
- **Estado persistido**: `QueryDbAsync<CasesDbContext, Case>(ctx => ctx.Set<Case>().SingleAsync(c => c.Id == id))`.
  Usa `Set<T>()`, porque los `DbSet` son `internal`.
- **Dapper**: cada query lleva al menos estos casos:
  - el camino feliz con los datos que crea el test;
  - el filtro y la paginación;
  - el not found;
  - el enum nativo leído como texto.

## Plantilla

```csharp
using Evidentia.Common.Domain;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Cases.Application.Cases.CreateCase;
using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.IntegrationTests.Cases.Cases.CreateCase;

public sealed class CreateCaseCommandTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Send_Should_PersistCaseInDraft_WhenCommandIsValid()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        var command = new CreateCaseCommand($"Case {Guid.NewGuid():N}", null);

        // Act - handlers that read ICurrentUser run as the given session
        Result<Guid> result = await SendAsync(command, owner);

        // Assert
        result.IsSuccess.ShouldBeTrue(result.IsFailure ? result.Error.ToDebugString() : null);

        Case stored = await QueryDbAsync<CasesDbContext, Case>(
            ctx => ctx.Set<Case>().SingleAsync(c => c.Id == result.Value));

        stored.Status.ShouldBe(CaseStatus.Draft);
        stored.OwnerId.ShouldBe(owner.UserId);
        stored.CreatedAt.ShouldNotBe(default);
    }
}
```

HTTP, comprobando el snake_case:

```csharp
TestSession owner = await SignInAsync();   // owner.Client sends the session cookie and X-Evidentia-Client

HttpResponseMessage response = await owner.Client.PostAsJsonAsync("/api/cases", new { title = "Unpaid invoice" });

response.StatusCode.ShouldBe(HttpStatusCode.OK);
using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
body.RootElement.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);
```

Errores, con `ProblemDetailsAssertions`:

```csharp
TestSession stranger = await SignInAsync();

HttpResponseMessage response = await stranger.Client.GetAsync($"/api/cases/{caseId}");

await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
```

Todo endpoint privado se prueba sin sesión (`CreateClient()` → 401 `Security.Unauthenticated`),
con otro usuario (404, o 403 si es por rol) y en el caso feliz. Para el rol `team`, inicia sesión
con `EvidentiaApiFactory.TeamEmail`. Las plantillas están en `Identity/AuthTests.cs`,
`Cases/CaseAccessTests.cs` y `Cases/StatisticsTests.cs`.

Las plantillas de health y de SignalR están en `tests/Evidentia.IntegrationTests/Host/` y
`Realtime/`.

## Eventos en segundo plano y tiempo real

- Los domain events y los mensajes de `IMessageScheduler` corren **asíncronos** (cola durable).
  Para afirmar su efecto, espera la condición con un timeout corto: haz polling con
  `QueryDbAsync`, o espera el `ReceiveCaseEvent` en un `HubConnection`. Nunca uses un
  `Task.Delay` fijo.
- Para el hub: `await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, session);`
  con un caso de ese usuario, luego `JoinCase` y un `TaskCompletionSource` con `WaitAsync(timeout)`.
- Un test que tarda unos 5 s suele indicar un handler que lanza una excepción y se reintenta
  (`RetryWithCooldown` empieza en 5 s). Busca la excepción antes de subir el timeout.

## Convenciones

- xUnit + Shouldly, con `// Arrange` / `// Act` / `// Assert`.
- Clases `{UseCase}{CommandTests|QueryTests|EndpointTests}` y métodos
  `{Verbo}_Should_{Resultado}_When{Condición}`.
- **Datos únicos por test**, usando `Guid` en títulos y nombres. Ningún test depende de otro ni
  necesita limpieza.
- **Nunca** afirmes sobre el estado global: conteos de una tabla, "el único caso" o la primera
  página sin filtro. Limita cada aserción a los datos que creó el propio test.
- Los errores se comparan por valor; las validaciones con `ShouldBeOfType<ValidationError>().Errors`
  y `ValidationCodes.X`.

## No

- Puertos o cadenas de conexión fijos (los contenedores exponen puertos aleatorios).
- Imágenes `latest`. Las imágenes se fijan en `EvidentiaApiFactory`; cámbialas solo ahí y
  consúltalo antes.
- El entorno `Development`: apunta a la infraestructura local. La factory usa `Testing`.
- Mocks de NSubstitute, SQLite, EF InMemory o un `DbConnection` falso.
- Un segundo proyecto de integración o una segunda `[CollectionDefinition]`.
- Llamar a `ai-engine` o `document-engine` reales, o a Claude: usa `Factory.Engines`.
- Cambiar código de producción para que un test pase, sin preguntar.

## Ejecutar

Necesita Docker corriendo. Si el pull falla con `authentication required`, hay credenciales viejas
de Docker Hub: haz `docker login`, o ejecuta una vez con `DOCKER_CONFIG` apuntando a un directorio
vacío.

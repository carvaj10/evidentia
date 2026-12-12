---
name: add-tests
description: Agrega pruebas unitarias con mocks (sin base de datos) para casos de uso existentes del backend de Evidentia. Cubre handlers con NSubstitute, validators con FluentValidation.TestHelper y entidades de dominio. Úsala cuando pidan agregar, mejorar o completar pruebas unitarias. Para lo que necesita una base real (SQL, persistencia, migraciones, endpoints, SignalR), usa add-integration-tests.
argument-hint: <caso de uso o funcionalidad, p. ej. "CloseCaseCommand" o "el módulo Evidences">
---

# Agregar pruebas unitarias (con mocks)

El proyecto tiene **exactamente dos tipos de pruebas** (`.claude/rules/testing.md`):

1. **Unitarias**, esta skill. Viven en `tests/Evidentia.Modules.{Module}.UnitTests` (y en
   `tests/Evidentia.Common.UnitTests` para Common). **No usan base de datos** y mockean todas las
   dependencias con NSubstitute. Prueban la lógica.
2. **De integración**, con la skill `add-integration-tests`. Prueban que todo funciona contra
   PostgreSQL y Redis reales.

Ninguno de los dos usa SQLite, EF InMemory ni un `DbConnection` falso.

## Flujo

1. **Ubica el slice** en `src/Modules/{Module}/...Application/{Aggregate}/{UseCase}/` y los métodos
   de dominio que llama. Lista cada resultado posible: cada `return Result.Failure(...)` y el
   camino feliz.
2. **Separa por tipo.**
   - Aquí van la lógica de los handlers, los validators, el dominio y los handlers que solo
     orquestan (eventos, mensajes, clientes de motores mockeados).
   - A `add-integration-tests` van las queries con Dapper (no tienen unitaria), la persistencia,
     las migraciones, los endpoints y SignalR.
3. **Busca lo que ya existe** en el proyecto de tests del módulo, y extiéndelo en lugar de
   duplicarlo. Si el proyecto no existe, créalo como indica
   [../add-feature/references/tests.md](../add-feature/references/tests.md#proyecto-del-módulo).
4. **Escribe los tests del handler**: uno por fallo y uno por el camino feliz, verificando con
   `Received` y `DidNotReceive`.
5. **Escribe los tests del validator**: uno por regla y uno completamente válido.
6. **Escribe los tests del dominio** para los métodos que se agregan o cambian, incluidos los
   domain events emitidos.
7. **Ejecuta** `dotnet test tests/Evidentia.Modules.{Module}.UnitTests` (no necesita Docker). Si
   el cambio también toca la base, sigue con `add-integration-tests`.

## Convenciones

- **Frameworks**: xUnit, Shouldly, NSubstitute y `FluentValidation.TestHelper` (viene en el
  paquete `FluentValidation`). Ya hay `global using` para `Xunit`, `Shouldly` y `NSubstitute`.
- **Mocks**:
  - repositorios e `I{Module}UnitOfWork` (el del módulo);
  - `ICaseEventPublisher`, `IMessageScheduler`, `IEventBus` e `ICacheService`;
  - `IFileStorage`, `IDateTimeProvider`, los `PublicApi` de otros módulos y los clientes de los
    motores.
- **Construcción**: el handler se crea con `new(...)`, pasando los mocks.
- **Stubs**: `repository.GetAsync(id, Arg.Any<CancellationToken>()).Returns(entity)`. Para un
  "no existe", `.Returns((Case?)null)`.
- **Verificación**:
  - éxito: `Received(1).Insert(Arg.Is<X>(...))` y `Received(1).SaveChangesAsync(...)`;
  - fallo: `DidNotReceive()` sobre las escrituras, el guardado y las publicaciones.
- **Aserciones**:
  - errores exactos: `result.Error.ShouldBe(CaseErrors.NotFound(id))`;
  - validators: `.WithErrorCode(ValidationCodes.X)`;
  - eventos: `entity.DomainEvents.ShouldContain(e => e is XDomainEvent)`.
- **Nombres**:
  - clases `{Handler}Tests`, `{Command}ValidatorTests` y `{Entity}Tests`;
  - métodos `{Método}_Should_{Resultado}_When{Condición}`.
- **Estructura**: `// Arrange` / `// Act` / `// Assert` en cada test.
- **Sin base**: un proyecto unitario no referencia Infrastructure por su DbContext. Si un test
  "necesita" uno, es de integración.

Plantillas completas: [../add-feature/references/tests.md](../add-feature/references/tests.md).

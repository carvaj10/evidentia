# Plantillas: pruebas unitarias

Hay **dos tipos de pruebas** (`.claude/rules/testing.md`):

- las **unitarias**, aquí: sin base de datos y con todo mockeado;
- las **de integración**: skill `add-integration-tests`.

Nunca se usan SQLite, EF InMemory ni un `DbConnection` falso.

## Proyecto del módulo

`tests/Evidentia.Modules.{Module}.UnitTests/`. Si no existe:

1. Copia `tests/Evidentia.Common.UnitTests/Evidentia.Common.UnitTests.csproj` con el nombre
   `Evidentia.Modules.{Module}.UnitTests.csproj`. El nombre es fijo, porque los `InternalsVisibleTo`
   ya apuntan a él.
2. Cambia las `ProjectReference` por
   `..\..\src\Modules\{Module}\Evidentia.Modules.{Module}.Application\Evidentia.Modules.{Module}.Application.csproj`.
   Agrega el Infrastructure del módulo solo si pruebas una pieza suya sin base de datos, como un
   cliente HTTP con un handler falso.
3. Agrégalo a `Evidentia.slnx`, en la carpeta `/tests/`.

Las carpetas reflejan el código: `{Aggregate}/{UseCase}/` y `{Aggregate}/{Entity}Tests.cs`.

## Handler

```csharp
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Application.Cases.CloseCase;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.UnitTests.Cases.CloseCase;

public sealed class CloseCaseCommandHandlerTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();

    private readonly ICaseRepository _caseRepository = Substitute.For<ICaseRepository>();
    private readonly ICasesUnitOfWork _unitOfWork = Substitute.For<ICasesUnitOfWork>();

    [Fact]
    public async Task Handle_Should_ReturnNotFound_WhenCaseDoesNotExist()
    {
        // Arrange
        var caseId = Guid.NewGuid();
        _caseRepository.GetWithMembersAsync(caseId, Arg.Any<CancellationToken>()).Returns((Case?)null);

        // Act
        Result result = await CreateHandler().Handle(new CloseCaseCommand(caseId), CancellationToken.None);

        // Assert
        result.Error.ShouldBe(CaseErrors.NotFound(caseId));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_CloseAndSave_WhenCaseIsOpen()
    {
        // Arrange
        var @case = Case.Create(OwnerId, "owner@example.com", "Unpaid invoice", null);
        _caseRepository.GetWithMembersAsync(@case.Id, Arg.Any<CancellationToken>()).Returns(@case);

        // Act
        Result result = await CreateHandler().Handle(new CloseCaseCommand(@case.Id), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        @case.Status.ShouldBe(CaseStatus.Closed);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // The signed-in user is the owner; a test for "someone else" passes another CurrentUserStub.
    private CloseCaseCommandHandler CreateHandler() =>
        new(_caseRepository, _unitOfWork, CurrentUserStub.Of(OwnerId, "owner@example.com"));
}
```

`CurrentUserStub` (en `Evidentia.Modules.Cases.UnitTests/Cases/`) devuelve un `ICurrentUser` mockeado.
Todo command sobre un caso tiene además un test de "otro usuario" que espera `CaseErrors.NotFound`.

- Hay un test por cada `Result.Failure` del handler y uno por el camino feliz.
- En el éxito se verifican las escrituras (`Received(1).Insert(Arg.Is<Case>(c => ...))` y
  `SaveChangesAsync`). En los fallos se verifica `DidNotReceive()`.
- Los errores se comparan **por valor**: `Error` tiene igualdad por `Code`, `Type` y `Parameters`.
- Lo que el handler emite se verifica con mocks:
  - `ICaseEventPublisher`: `Received(1).PublishAsync(caseId, CaseEventTypes.X, Arg.Any<object?>(), Arg.Any<CancellationToken>())`;
  - `IMessageScheduler`: `Received(1).EnqueueAsync(Arg.Is<ExtractEvidence>(m => m.EvidenceId == id), Arg.Any<CancellationToken>())`;
  - `IEventBus`: igual que los anteriores;
  - clientes de los motores: se configuran con `.Returns(...)`.
- La hora se fija con `IDateTimeProvider`: `_dateTimeProvider.UtcNow.Returns(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc))`.
- Que el dato quede realmente guardado lo prueba la integración, no este test.

## Validator

```csharp
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Cases.CreateCase;
using FluentValidation.TestHelper;

namespace Evidentia.Modules.Cases.UnitTests.Cases.CreateCase;

public sealed class CreateCaseCommandValidatorTests
{
    private readonly CreateCaseCommandValidator _validator = new();

    private static CreateCaseCommand ValidCommand(string title = "Unpaid invoice") => new(title, null);

    [Fact]
    public void Validate_Should_Pass_WhenCommandIsValid()
    {
        // Act
        TestValidationResult<CreateCaseCommand> result = _validator.TestValidate(ValidCommand());

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_Should_FailWithRequired_WhenTitleIsBlank(string title)
    {
        // Act
        TestValidationResult<CreateCaseCommand> result = _validator.TestValidate(ValidCommand(title));

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Title).WithErrorCode(ValidationCodes.Required);
    }
}
```

- Cada regla tiene su test de fallo, y hay un test con el command completamente válido.
- Se afirma con `.WithErrorCode(ValidationCodes.X)`, nunca por texto.
- Los validators son `internal`. El test los ve gracias al `InternalsVisibleTo` del Application.

## Dominio

```csharp
public sealed class CaseTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();

    [Fact]
    public void Create_Should_StartInDraftAndRaiseCreatedEvent()
    {
        // Act
        var @case = Case.Create(OwnerId, "owner@example.com", "Unpaid invoice", null);

        // Assert
        @case.Status.ShouldBe(CaseStatus.Draft);
        @case.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<CaseCreatedDomainEvent>().CaseId.ShouldBe(@case.Id);
    }

    [Fact]
    public void StartAnalysis_Should_Fail_WhenCaseIsDraft()
    {
        // Arrange
        var @case = Case.Create(OwnerId, "owner@example.com", "Unpaid invoice", null);

        // Act
        Result result = @case.StartAnalysis();

        // Assert
        result.Error.Code.ShouldBe("Cases.InvalidStatusTransition");
        @case.Status.ShouldBe(CaseStatus.Draft);
    }
}
```

## Ejecutar

```bash
dotnet test tests/Evidentia.Modules.{Module}.UnitTests     # no necesita Docker
```

# Plantillas: slice de command

Los archivos van en `src/Modules/{Module}/Evidentia.Modules.{Module}.Application/{Aggregate}/{UseCase}/`.
Los ejemplos usan `Case` y son ilustrativos: adapta los nombres a la entidad real. La referencia más
fiel es el código de `Cases` (`CreateCase`, `InviteCaseMember`); aquí `Parties` solo ilustra cómo
validar una colección.

## Command

```csharp
using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.CreateCase;

public sealed record CreateCaseCommand(string Title, string? Description, IReadOnlyCollection<PartyDto> Parties)
    : ICommand<Guid>;

public sealed record PartyDto(string Name, PartyRole Role);
```

- `ICommand` → el handler devuelve `Result` y el endpoint responde 204.
- `ICommand<T>` → el handler devuelve `Result<T>`, casi siempre el `Id` creado, y el endpoint
  responde 200 con `{ id }`.

## Validator

```csharp
using Evidentia.Common.Domain;
using FluentValidation;

namespace Evidentia.Modules.Cases.Application.Cases.CreateCase;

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

        RuleFor(c => c.Description)
            .MaximumLength(4000)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = "description", max = 4000 });

        RuleForEach(c => c.Parties).ChildRules(party =>
        {
            party.RuleFor(p => p.Name)
                .NotEmpty()
                .WithErrorCode(ValidationCodes.Required)
                .WithState(_ => new { field = "parties.name" });

            party.RuleFor(p => p.Role)
                .IsInEnum()
                .WithErrorCode(ValidationCodes.InvalidEnum)
                .WithState(_ => new { field = "parties.role" });
        });
    }
}
```

- Códigos disponibles en `ValidationCodes`:
  - presencia y longitud: `Required`, `MaxLength`, `MinLength`, `MustBeEmpty`;
  - formato: `InvalidEmail`, `InvalidEnum`, `InvalidFormat`;
  - rangos: `MustBeGreaterThan(OrEqualTo)`, `MustBeLessThanOrEqualTo`, `MustBeBetween`;
  - otros: `NotUnique`, `FileTooLarge`, `UnsupportedFileType`.
- Si ninguno encaja, agrega la constante y su entrada en `ValidationErrorCatalog` (ES/EN).
- `field` lleva el nombre **tal como lo ve el cliente** (snake_case). Los demás parámetros (`max`,
  `min`…) coinciden con los placeholders del catálogo.
- `.WithErrorCode` y `.WithState` se repiten después de **cada** validador.
- ❌ No uses `.WithMessage`, no toques la base y no metas reglas de negocio aquí.

## Handler

```csharp
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.CreateCase;

public sealed class CreateCaseCommandHandler(
    ICaseRepository caseRepository,
    ICasesUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : ICommandHandler<CreateCaseCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateCaseCommand command, CancellationToken cancellationToken)
    {
        // The owner is the signed-in user, never a field of the command (auth.md).
        var @case = Case.Create(currentUser.UserId, currentUser.Email, command.Title, command.Description);

        foreach (PartyDto party in command.Parties)
        {
            @case.AddParty(party.Name, party.Role);
        }

        caseRepository.Insert(@case);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return @case.Id;
    }
}
```

### Command sobre una entidad existente (devuelve `Result`)

```csharp
public sealed class CloseCaseCommandHandler(
    ICaseRepository caseRepository,
    ICasesUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : ICommandHandler<CloseCaseCommand>
{
    public async Task<Result> Handle(CloseCaseCommand command, CancellationToken cancellationToken)
    {
        Case? @case = await caseRepository.GetWithMembersAsync(command.CaseId, cancellationToken);

        // Not visible = not found: never reveal that someone else's case exists.
        if (@case is null || !@case.CanBeSeenBy(currentUser.UserId, currentUser.Email))
        {
            return Result.Failure(CaseErrors.NotFound(command.CaseId));
        }

        Result result = @case.Close();

        if (result.IsFailure)
        {
            return result;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
```

Notas:

- Se inyecta el **`I{Module}UnitOfWork` del módulo**, nunca `IUnitOfWork`.
- El usuario sale de `ICurrentUser`, y todo command sobre un caso comprueba primero que lo ve.
- `CreatedAt`/`UpdatedAt` los pone el interceptor. Los domain events los publica el interceptor
  después del commit.
- Si el command invalida datos cacheados, llama a
  `cacheService.RemoveAsync("cases:case:{id}", ...)` **después** de `SaveChangesAsync`.
- Si el command debe disparar trabajo largo, llama a `messageScheduler.EnqueueAsync(new X(...))`
  después de guardar.
- ❌ Ningún command usa Dapper ni SQL crudo.

## Agregados al dominio (si faltan)

Ver la skill `add-entity`. Ejemplo rápido:

```csharp
// CaseErrors.cs
public static readonly Error AlreadyClosed = Error.Problem("Cases.AlreadyClosed");

// CaseErrorCatalog.cs (+ register it in ErrorCatalogEndpoint if the catalog is new)
["Cases.AlreadyClosed"] = new(ErrorType.Problem, "El caso ya está cerrado", "The case is already closed"),
```

## Mensaje y handler en segundo plano (opcional)

```csharp
public sealed record ExtractEvidence(Guid EvidenceId);

public sealed class ExtractEvidenceHandler(
    IEvidenceRepository evidenceRepository,
    IDocumentEngineClient documentEngine,
    IEvidencesUnitOfWork unitOfWork)
{
    public async Task Handle(ExtractEvidence message, CancellationToken cancellationToken)
    {
        Evidence? evidence = await evidenceRepository.GetAsync(message.EvidenceId, cancellationToken);

        if (evidence is null || evidence.Status is not EvidenceStatus.Pending)
        {
            return; // idempotent: already processed or removed
        }

        Result<ExtractionResult> extraction = await documentEngine.ExtractAsync(evidence.StoragePath, cancellationToken);

        if (extraction.IsSuccess)
        {
            evidence.MarkProcessed(extraction.Value);
        }
        else
        {
            evidence.MarkFailed(extraction.Error.Code);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken); // raises evidence.processed/failed via domain events
    }
}
```

- Es `public sealed`, termina en `Handler` y tiene `Handle(mensaje, ct)`. No pasa por `Sender` ni
  por los validators.
- Debe ser **idempotente**: la cola puede reentregar el mensaje.
- Un error transitorio (el motor caído) se deja propagar como excepción y Wolverine lo reintenta.
  Un error definitivo se guarda como estado de la entidad.

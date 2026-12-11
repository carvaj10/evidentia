# Plantillas: endpoint

Va un archivo por caso de uso, en
`src/Modules/{Module}/Evidentia.Modules.{Module}.Presentation/{Aggregate}/{UseCase}.cs`. Implementa
`IEndpoint` y se descubre solo, sin registro.

La ruta va **sin `/api`**: lo agrega el grupo en `Program.cs`.

## Command con valor (POST → 200)

```csharp
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.CreateCase;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class CreateCase : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases", async (CreateCaseRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateCaseCommand(request.Title ?? string.Empty, request.Description),
                cancellationToken);

            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .WithName("CreateCase")
        .WithSummary("Create case")
        .WithDescription("Creates a dispute case in draft status, owned by the signed-in user, and returns its id.")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }

    internal sealed record CreateCaseRequest(string? Title, string? Description);
}
```

El JSON de entrada llega en snake_case (`{ "title": "...", "parties": [...] }`) y se bindea solo.

## Command sin valor (POST de acción, PUT o DELETE → 204)

```csharp
internal sealed class CloseCase : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases/{caseId:guid}/close", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new CloseCaseCommand(caseId), cancellationToken);

            return result.Match(Results.NoContent, ApiResults.Problem);
        })
        .WithName("CloseCase")
        .WithSummary("Close case")
        .WithDescription("Closes the case. Closed cases accept no new evidence.")
        .Produces(StatusCodes.Status204NoContent)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }
}
```

## Trabajo encolado (→ 202)

```csharp
app.MapPost("cases/{caseId:guid}/analyze", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
{
    Result result = await sender.Send(new StartCaseAnalysisCommand(caseId), cancellationToken);

    return result.Match(() => Results.Accepted(), ApiResults.Problem);
})
```

El progreso llega al frontend por SignalR (`agent.*`), no haciendo polling sobre este endpoint.

## Query (GET → 200)

```csharp
internal sealed class GetCases : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases", async (
            ISender sender,
            CancellationToken cancellationToken,
            int page = 1,
            [FromQuery(Name = "page_size")] int pageSize = 20) =>
        {
            Result<PagedList<CaseSummaryResponse>> result =
                await sender.Send(new GetCasesQuery(page, pageSize), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCases")
        .WithSummary("List cases")
        .WithDescription("Paged list, newest first, of the cases the signed-in user owns or was invited to.")
        .Produces<PagedList<CaseSummaryResponse>>(StatusCodes.Status200OK)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }
}
```

## Subida de archivo (multipart → 200)

```csharp
app.MapPost("cases/{caseId:guid}/evidences", async (
        Guid caseId, IFormFile? file, ISender sender, CancellationToken cancellationToken) =>
    {
        // Without a file the validator answers Validation.Required for "file".
        await using Stream content = file?.OpenReadStream() ?? Stream.Null;

        Result<Guid> result = await sender.Send(
            new UploadEvidenceCommand(caseId, file?.FileName ?? string.Empty, file?.Length ?? 0, content),
            cancellationToken);

        return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
    })
    .DisableAntiforgery()   // CSRF is covered by the X-Evidentia-Client header and SameSite
    .WithMetadata(new RequestSizeLimitAttribute(Evidence.MaxFileSizeBytes + 1024 * 1024)) // file + multipart overhead
    .WithName("UploadEvidence")
    .WithSummary("Upload evidence")
    .WithDescription("Stores a file as evidence of the case and queues its extraction.")
    .Produces(StatusCodes.Status200OK)
    .WithStandardProblemResponses()
    .WithTags(Tags.Evidences);
```

## Reglas

- `internal sealed class`, un endpoint por clase y por archivo, con el nombre del caso de uso.
- Rutas en minúsculas y recurso en plural. Todo `Guid` de ruta lleva `:guid`. Los parámetros de
  query van en snake_case.
- `{Verbo}{Entidad}Request` es interno y solo existe si hay body.
- Siempre se usa `ISender.Send(..., cancellationToken)`. Nunca un repositorio, un DbContext o un
  handler directo.
- La documentación se encadena completa: `WithName`, `WithSummary`, `WithDescription`, `Produces`,
  `WithStandardProblemResponses()` y `WithTags`. Si el tag es nuevo, agrégalo a `Tags.cs`.
- Los fallos **solo** se devuelven con `ApiResults.Problem`, que garantiza `errors[]`.
- **Privado por defecto** (FallbackPolicy): no agregues `.RequireAuthorization()` sin política.
  Documenta `.ProducesProblem(StatusCodes.Status401Unauthorized)`. Solo el equipo:
  `.RequireAuthorization(AuthorizationPolicies.Team)` y `.ProducesProblem(StatusCodes.Status403Forbidden)`.
  Público: `.AllowAnonymous()` con un comentario de por qué. Ver `auth.md`.
- El usuario nunca va en la ruta ni en el body: el handler usa `ICurrentUser`.

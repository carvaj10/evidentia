---
paths:
  - "src/Modules/**/*.Presentation/**/*.cs"
  - "src/Common/Evidentia.Common.Presentation/**/*.cs"
  - "src/API/Evidentia.Api/Endpoints/**/*.cs"
---

# Capa Presentation

Los endpoints HTTP (Minimal APIs) transforman un request en un Command o una Query y un `Result` en
una respuesta HTTP. **No contienen lógica de negocio.**

## Estructura

```
Evidentia.Modules.{Module}.Presentation/
├── {Aggregate}/
│   ├── CreateCase.cs        # un endpoint por archivo, nombrado como el caso de uso
│   ├── GetCase.cs
│   └── GetCases.cs
├── Tags.cs                  # internal static class Tags { public const string Cases = "Cases"; }
└── AssemblyReference.cs
```

Los endpoints se descubren solos (`AddEndpoints` en `{Module}Module` y `MapEndpoints` en
`Program.cs`). Nunca se registran a mano.

## Endpoint

```csharp
internal sealed class CreateCase : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases", async (CreateCaseRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateCaseCommand(request.Title, request.Description),
                cancellationToken);

            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .WithName("CreateCase")
        .WithSummary("Create case")
        .WithDescription("Creates a case in draft status.")
        .Produces(StatusCodes.Status200OK)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }

    internal sealed record CreateCaseRequest(string Title, string? Description);
}
```

- Es `internal sealed class`, un endpoint por clase y por archivo.
- **La ruta va sin `/api`**, que lo agrega el grupo en `Program.cs`. Así, `"cases"` se sirve como
  `/api/cases`.
- Rutas en minúsculas, con el recurso en plural y kebab-case si hace falta (`cases/{caseId:guid}/evidences`).
  Todo `Guid` de ruta lleva `:guid`.
- El body es una clase o un record interno `{Verbo}{Entidad}Request`, nunca `Request` a secas. Se
  escribe en PascalCase y en JSON llega en snake_case solo (`case_id`).
- Envía el command o la query con `ISender` y propaga el `CancellationToken`.
- La conversión siempre usa `result.Match(onSuccess, ApiResults.Problem)`:
  - `Results.Ok(...)` si hay valor;
  - `Results.NoContent` para un `ICommand` sin valor;
  - `Results.Accepted(...)` si se encola trabajo en segundo plano.
- La documentación se encadena **completa**: `WithName`, `WithSummary`, `WithDescription`,
  `Produces<T>`, `WithStandardProblemResponses()` y `WithTags`.

### Prohibido

- ❌ Lógica de negocio, repositorios o el `DbContext` en un endpoint.
- ❌ Devolver entidades del dominio.
- ❌ Escribir respuestas de error a mano: siempre se usa `ApiResults.Problem`.
- ❌ Varios endpoints en una sola clase.

## Errores: Problem Details con `errors[]` siempre

```jsonc
// 404
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.4",
  "title": "Cases.NotFound",
  "status": 404,
  "errors": [
    { "code": "Cases.NotFound", "type": "not_found", "parameters": { "caseId": "0193f..." } }
  ]
}
```

- El cliente siempre lee `errors[]`. Un error de dominio llega como un array de un elemento, y un
  `ValidationError` llega con todas sus fallas.
- El texto se arma en el frontend: busca `code` en `GET /api/error-catalog` y reemplaza los
  `{placeholders}` con `parameters`.
- Para el mapeo de `ErrorType` a código HTTP, ver la tabla en `domain.md`.
- Una excepción no controlada la convierte `GlobalExceptionHandler` en un 500 con el mismo formato.

## Subida de archivos (evidencias)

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
    .WithMetadata(new RequestSizeLimitAttribute(Evidence.MaxFileSizeBytes + 1024 * 1024))   // file + multipart overhead
    ...
```

- `IFormFile` necesita `.DisableAntiforgery()`. Sin eso, la API falla en runtime porque no hay
  middleware de antiforgery.
- El límite de tamaño por defecto de Kestrel es de unos 30 MB. Súbelo **solo en ese endpoint**, a
  partir de la constante del dominio (`Evidence.MaxFileSizeBytes`, 50 MB), que también usa el
  validator.
- `IFormFile?` es nullable: sin archivo, el validator responde `Validation.Required` con
  `field: "file"` en lugar de un 400 sin código del binding.
- El validator del command revisa el tamaño y la extensión con `ValidationCodes.FileTooLarge` y
  `ValidationCodes.UnsupportedFileType`. El handler comprueba además los primeros bytes
  (`EvidenceFileFormat.Matches`).
- El `Content-Type` que manda el cliente **no se usa**: el tipo sale de la extensión validada.
- El nombre original del archivo se guarda como dato, pero **nunca** se usa como ruta en disco.
- La descarga (`Results.File`) va como adjunto y con `X-Content-Type-Options: nosniff`: un
  archivo subido nunca se interpreta como HTML en el origen de la API.

## Autenticación y autorización

Detalle en `auth.md`. Lo que afecta a cada endpoint:

- **Privado por defecto**: la `FallbackPolicy` exige sesión. ❌ No agregues
  `.RequireAuthorization()` sin política: ya está aplicada.
- Público solo con `.AllowAnonymous()` y un comentario de por qué (hoy: `/health`,
  `/api/error-catalog`, `/docs`, `/openapi`, `POST /api/auth/google` y `POST /api/auth/logout`).
- Solo el equipo Evidentia: `.RequireAuthorization(AuthorizationPolicies.Team)`.
- Documenta `.ProducesProblem(StatusCodes.Status401Unauthorized)` en todo endpoint privado, y 403
  si lleva política.
- El usuario **nunca** llega en la ruta ni en el body: el handler lo lee de `ICurrentUser`.
- Un recurso que el usuario no puede ver responde 404, igual que uno que no existe.
- Los métodos que cambian algo exigen la cabecera `X-Evidentia-Client` (CSRF). El middleware lo
  hace solo; las pruebas usan `CreateClient()`, que ya la envía.

## Endpoints transversales (en `Evidentia.Api`, no en los módulos)

| Ruta | Qué es |
|---|---|
| `GET /health` | health checks de PostgreSQL y Redis |
| `GET /api/error-catalog` | catálogo ES/EN de todos los códigos de error |
| `GET /docs` y `/openapi/v1.json` | Scalar y OpenAPI (salvo en producción) |
| `/hubs/cases` | hub SignalR (ver `realtime.md`) |

## Convenciones de URL

| Acción | Método | Ruta | Respuesta |
|---|---|---|---|
| Crear | POST | `cases` | 200 `{ id }` |
| Listar | GET | `cases?page=1&page_size=20` | 200 `PagedList` |
| Obtener | GET | `cases/{caseId:guid}` | 200 |
| Actualizar | PUT | `cases/{caseId:guid}` | 204 |
| Eliminar | DELETE | `cases/{caseId:guid}` | 204 |
| Acción | POST | `cases/{caseId:guid}/analyze` | 202 (si encola trabajo) o 204 |
| Subrecurso | POST/GET | `cases/{caseId:guid}/evidences` | — |

Los parámetros de query van en snake_case (`[FromQuery(Name = "page_size")] int pageSize`), igual
que el JSON.

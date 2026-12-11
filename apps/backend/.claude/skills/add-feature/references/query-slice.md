# Plantillas: slice de query

Los archivos van en `src/Modules/{Module}/Evidentia.Modules.{Module}.Application/{Aggregate}/{UseCase}/`.

Una query solo lee: no tiene `SaveChangesAsync` ni domain events, y casi nunca lleva validator.
Usa **Dapper, no EF Core**.

## Query y Response

```csharp
using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Cases.Application.Cases.GetCase;

public sealed record GetCaseQuery(Guid CaseId) : IQuery<CaseResponse>;

// Matches packages/contracts/case.schema.json once serialized (snake_case).
public sealed record CaseResponse(
    Guid Id,
    string Title,
    string? Description,
    string Status,          // native enum read as ::text -> already "draft", "collecting"...
    DateTime CreatedAt,
    DateTime UpdatedAt);
```

- Cada slice tiene su propio Response: no compartas DTOs entre slices aunque hoy se parezcan.
- Si el Response sirve un recurso del contrato, sus campos son los del schema y ninguno más.

## Handler: un elemento

```csharp
using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.GetCase;

public sealed class GetCaseQueryHandler(IDbConnectionFactory dbConnectionFactory, ICurrentUser currentUser)
    : IQueryHandler<GetCaseQuery, CaseResponse>
{
    public async Task<Result<CaseResponse>> Handle(GetCaseQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 c.id AS {nameof(CaseResponse.Id)},
                 c.title AS {nameof(CaseResponse.Title)},
                 c.description AS {nameof(CaseResponse.Description)},
                 c.status::text AS {nameof(CaseResponse.Status)},
                 c.created_at AS {nameof(CaseResponse.CreatedAt)},
                 c.updated_at AS {nameof(CaseResponse.UpdatedAt)}
             FROM cases.cases c
             WHERE c.id = @CaseId
               AND {CaseAccessSql.VisibleToUser}
             """;

        // Not visible = not found (auth.md): the access filter is part of the WHERE.
        CaseResponse? response = await connection.QuerySingleOrDefaultAsync<CaseResponse>(
            new CommandDefinition(
                sql,
                new { query.CaseId, currentUser.UserId, currentUser.Email },
                cancellationToken: cancellationToken));

        if (response is null)
        {
            return Result.Failure<CaseResponse>(CaseErrors.NotFound(query.CaseId));
        }

        return response;
    }
}
```

## Handler: listado paginado

La plantilla real es `GetCasesQueryHandler` (Cases): `COUNT(*)::int` y la página en un solo
`QueryMultipleAsync`, las dos con `WHERE {CaseAccessSql.VisibleToUser}`, y `@UserId`/`@Email` de
`ICurrentUser`. Forma resumida:

```csharp
const string sql =
    $"""
     SELECT COUNT(*)::int FROM cases.cases c WHERE {CaseAccessSql.VisibleToUser};

     SELECT c.id AS {nameof(CaseSummaryResponse.Id)}, ...
     FROM cases.cases c
     WHERE {CaseAccessSql.VisibleToUser}
     ORDER BY c.created_at DESC, c.id DESC
     LIMIT @PageSize OFFSET @Offset;
     """;

var parameters = new { currentUser.UserId, currentUser.Email, query.PageSize, Offset = (query.Page - 1) * query.PageSize };

await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
    new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));

int totalCount = await grid.ReadSingleAsync<int>();
List<CaseSummaryResponse> items = (await grid.ReadAsync<CaseSummaryResponse>()).AsList();

return new PagedList<CaseSummaryResponse>(items, query.Page, query.PageSize, totalCount);
```

- El validator de la query comprueba `Page >= 1` y `1 <= PageSize <= 100`, con
  `ValidationCodes.MustBeGreaterThanOrEqualTo` y `MustBeBetween`.
- El orden debe ser **estable**: siempre se desempata por `id`.

## Notas

- ❌ Nunca uses el `{Module}DbContext` en una query, aunque parezca bastante simple para LINQ.
- El SQL va en snake_case y **siempre con el schema calificado** (`cases.cases`,
  `evidences.evidences`). Solo se leen tablas del propio módulo.
- Los enums nativos se leen con `::text`; con eso, el valor ya está en el formato del contrato.
- Los parámetros siempre van con `@Parametro`, nunca concatenados en el SQL.
- **Caché** (opcional, solo para lecturas calientes): `ICacheService.GetAsync` y `SetAsync` con
  la clave `{module}:{entity}:{id}`. Cada command que cambie esos datos debe invalidarla. Si no
  sabes enumerar las claves afectadas, no caches.
- Este SQL **solo** se prueba con integración (`add-integration-tests`), nunca con unitarias.

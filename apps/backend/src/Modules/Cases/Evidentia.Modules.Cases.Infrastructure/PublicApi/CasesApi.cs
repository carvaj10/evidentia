using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Data;
using Evidentia.Modules.Cases.PublicApi;

namespace Evidentia.Modules.Cases.Infrastructure.PublicApi;

internal sealed class CasesApi(IDbConnectionFactory dbConnectionFactory) : ICasesApi
{
    public async Task<CaseSnapshot?> GetAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 c.id AS {nameof(CaseSnapshot.Id)},
                 c.owner_id AS {nameof(CaseSnapshot.OwnerId)},
                 c.title AS {nameof(CaseSnapshot.Title)},
                 c.description AS {nameof(CaseSnapshot.Description)},
                 c.status::text AS {nameof(CaseSnapshot.Status)},
                 c.created_at AS {nameof(CaseSnapshot.CreatedAt)},
                 c.updated_at AS {nameof(CaseSnapshot.UpdatedAt)}
             FROM cases.cases c
             WHERE c.id = @CaseId
             """;

        return await connection.QuerySingleOrDefaultAsync<CaseSnapshot>(
            new CommandDefinition(sql, new { CaseId = caseId }, cancellationToken: cancellationToken));
    }
}

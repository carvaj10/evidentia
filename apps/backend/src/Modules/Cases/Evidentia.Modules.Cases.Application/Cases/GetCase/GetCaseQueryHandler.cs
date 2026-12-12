using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.GetCase;

// A case the user can't see answers exactly like one that doesn't exist (404).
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

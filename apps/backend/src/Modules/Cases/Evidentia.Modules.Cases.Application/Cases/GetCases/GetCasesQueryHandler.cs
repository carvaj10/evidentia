using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Paging;
using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Application.Cases.GetCases;

public sealed class GetCasesQueryHandler(IDbConnectionFactory dbConnectionFactory, ICurrentUser currentUser)
    : IQueryHandler<GetCasesQuery, PagedList<CaseSummaryResponse>>
{
    public async Task<Result<PagedList<CaseSummaryResponse>>> Handle(GetCasesQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT COUNT(*)::int
             FROM cases.cases c
             WHERE {CaseAccessSql.VisibleToUser};

             SELECT
                 c.id AS {nameof(CaseSummaryResponse.Id)},
                 c.title AS {nameof(CaseSummaryResponse.Title)},
                 c.status::text AS {nameof(CaseSummaryResponse.Status)},
                 (c.owner_id = @UserId) AS {nameof(CaseSummaryResponse.IsOwner)},
                 c.created_at AS {nameof(CaseSummaryResponse.CreatedAt)},
                 c.updated_at AS {nameof(CaseSummaryResponse.UpdatedAt)}
             FROM cases.cases c
             WHERE {CaseAccessSql.VisibleToUser}
             ORDER BY c.created_at DESC, c.id DESC
             LIMIT @PageSize OFFSET @Offset;
             """;

        var parameters = new
        {
            currentUser.UserId,
            currentUser.Email,
            query.PageSize,
            Offset = (query.Page - 1) * query.PageSize,
        };

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));

        int totalCount = await grid.ReadSingleAsync<int>();
        List<CaseSummaryResponse> items = (await grid.ReadAsync<CaseSummaryResponse>()).AsList();

        return new PagedList<CaseSummaryResponse>(items, query.Page, query.PageSize, totalCount);
    }
}

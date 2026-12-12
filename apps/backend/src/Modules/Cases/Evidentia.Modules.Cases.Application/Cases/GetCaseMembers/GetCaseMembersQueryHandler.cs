using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Domain.Cases;

namespace Evidentia.Modules.Cases.Application.Cases.GetCaseMembers;

// Owner and invited people can see who else has access.
public sealed class GetCaseMembersQueryHandler(IDbConnectionFactory dbConnectionFactory, ICurrentUser currentUser)
    : IQueryHandler<GetCaseMembersQuery, CaseMembersResponse>
{
    public async Task<Result<CaseMembersResponse>> Handle(GetCaseMembersQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 c.owner_email AS {nameof(CaseOwnerRow.OwnerEmail)},
                 (c.owner_id = @UserId) AS {nameof(CaseOwnerRow.IsOwner)}
             FROM cases.cases c
             WHERE c.id = @CaseId
               AND {CaseAccessSql.VisibleToUser};

             SELECT
                 m.email AS {nameof(CaseMemberResponse.Email)},
                 m.invited_at AS {nameof(CaseMemberResponse.InvitedAt)}
             FROM cases.case_members m
             WHERE m.case_id = @CaseId
             ORDER BY m.invited_at, m.id;
             """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(
                sql,
                new { query.CaseId, currentUser.UserId, currentUser.Email },
                cancellationToken: cancellationToken));

        CaseOwnerRow? owner = await grid.ReadSingleOrDefaultAsync<CaseOwnerRow>();

        if (owner is null)
        {
            return Result.Failure<CaseMembersResponse>(CaseErrors.NotFound(query.CaseId));
        }

        List<CaseMemberResponse> members = (await grid.ReadAsync<CaseMemberResponse>()).AsList();

        return new CaseMembersResponse(owner.OwnerEmail, owner.IsOwner, members);
    }

    private sealed record CaseOwnerRow(string OwnerEmail, bool IsOwner);
}

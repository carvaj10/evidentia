using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Domain.Users;

namespace Evidentia.Modules.Identity.Application.Users.GetCurrentUser;

public sealed class GetCurrentUserQueryHandler(IDbConnectionFactory dbConnectionFactory, ICurrentUser currentUser)
    : IQueryHandler<GetCurrentUserQuery, CurrentUserResponse>
{
    public async Task<Result<CurrentUserResponse>> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 id AS {nameof(UserRow.Id)},
                 email AS {nameof(UserRow.Email)},
                 name AS {nameof(UserRow.Name)},
                 picture_url AS {nameof(UserRow.PictureUrl)}
             FROM identity.users
             WHERE id = @UserId
             """;

        UserRow? row = await connection.QuerySingleOrDefaultAsync<UserRow>(
            new CommandDefinition(sql, new { currentUser.UserId }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<CurrentUserResponse>(UserErrors.NotFound(currentUser.UserId));
        }

        return new CurrentUserResponse(
            row.Id,
            row.Email,
            row.Name,
            row.PictureUrl is null ? null : new Uri(row.PictureUrl),
            currentUser.IsTeamMember ? Roles.Team : Roles.Client);
    }

    private sealed record UserRow(Guid Id, string Email, string Name, string? PictureUrl);
}

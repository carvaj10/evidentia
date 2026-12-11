using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;

namespace Evidentia.Modules.Identity.Application.Users.GetUserStatistics;

// Evidentia team only (the endpoint requires the "team" policy). Team/client counts use the role
// recorded at each user's last sign-in.
public sealed class GetUserStatisticsQueryHandler(IDbConnectionFactory dbConnectionFactory, IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetUserStatisticsQuery, UserStatisticsResponse>
{
    public async Task<Result<UserStatisticsResponse>> Handle(GetUserStatisticsQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 COUNT(*)::int AS {nameof(UserStatisticsResponse.TotalUsers)},
                 COUNT(*) FILTER (WHERE role = 'team')::int AS {nameof(UserStatisticsResponse.TeamUsers)},
                 COUNT(*) FILTER (WHERE role = 'client')::int AS {nameof(UserStatisticsResponse.ClientUsers)},
                 COUNT(*) FILTER (WHERE created_at >= @Since30Days)::int AS {nameof(UserStatisticsResponse.NewUsersLastMonth)},
                 COUNT(*) FILTER (WHERE last_sign_in_at >= @Since7Days)::int AS {nameof(UserStatisticsResponse.ActiveUsersLastWeek)}
             FROM identity.users
             """;

        DateTime utcNow = dateTimeProvider.UtcNow;

        UserStatisticsResponse statistics = await connection.QuerySingleAsync<UserStatisticsResponse>(
            new CommandDefinition(
                sql,
                new { Since30Days = utcNow.AddDays(-30), Since7Days = utcNow.AddDays(-7) },
                cancellationToken: cancellationToken));

        return statistics;
    }
}

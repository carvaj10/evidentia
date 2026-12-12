using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Application.Cases.GetCaseStatistics;

// Evidentia team only (the endpoint requires the "team" policy).
public sealed class GetCaseStatisticsQueryHandler(IDbConnectionFactory dbConnectionFactory, IDateTimeProvider dateTimeProvider)
    : IQueryHandler<GetCaseStatisticsQuery, CaseStatisticsResponse>
{
    public async Task<Result<CaseStatisticsResponse>> Handle(GetCaseStatisticsQuery query, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 COUNT(*)::int AS {nameof(Row.TotalCases)},
                 COUNT(*) FILTER (WHERE created_at >= @Since30Days)::int AS {nameof(Row.NewCasesLastMonth)},
                 COUNT(DISTINCT owner_id)::int AS {nameof(Row.UsersWithCases)},
                 (SELECT COUNT(*) FROM cases.case_members)::int AS {nameof(Row.TotalInvitations)},
                 COUNT(*) FILTER (WHERE status = 'draft')::int AS {nameof(Row.Draft)},
                 COUNT(*) FILTER (WHERE status = 'collecting')::int AS {nameof(Row.Collecting)},
                 COUNT(*) FILTER (WHERE status = 'analyzing')::int AS {nameof(Row.Analyzing)},
                 COUNT(*) FILTER (WHERE status = 'negotiating')::int AS {nameof(Row.Negotiating)},
                 COUNT(*) FILTER (WHERE status = 'closed')::int AS {nameof(Row.Closed)}
             FROM cases.cases
             """;

        Row row = await connection.QuerySingleAsync<Row>(
            new CommandDefinition(
                sql,
                new { Since30Days = dateTimeProvider.UtcNow.AddDays(-30) },
                cancellationToken: cancellationToken));

        return new CaseStatisticsResponse(
            row.TotalCases,
            row.NewCasesLastMonth,
            row.UsersWithCases,
            row.TotalInvitations,
            new CaseStatusCounts(row.Draft, row.Collecting, row.Analyzing, row.Negotiating, row.Closed));
    }

    private sealed record Row(
        int TotalCases,
        int NewCasesLastMonth,
        int UsersWithCases,
        int TotalInvitations,
        int Draft,
        int Collecting,
        int Analyzing,
        int Negotiating,
        int Closed);
}

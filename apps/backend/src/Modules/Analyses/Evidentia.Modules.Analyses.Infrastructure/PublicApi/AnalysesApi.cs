using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Clock;
using Evidentia.Common.Application.Data;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Analyses.PublicApi;

namespace Evidentia.Modules.Analyses.Infrastructure.PublicApi;

internal sealed class AnalysesApi(IDbConnectionFactory dbConnectionFactory, IDateTimeProvider dateTimeProvider) : IAnalysesApi
{
    public async Task<bool> IsAnalyzingAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT EXISTS (
                SELECT 1
                FROM analyses.analysis_runs r
                WHERE r.case_id = @CaseId
                  AND r.status IN ('queued', 'running')
                  AND r.updated_at >= @MovedSince)
            """;

        return await connection.ExecuteScalarAsync<bool>(new CommandDefinition(
            sql,
            new { CaseId = caseId, MovedSince = dateTimeProvider.UtcNow - AnalysisRun.AbandonedAfter },
            cancellationToken: cancellationToken));
    }
}

using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Data;
using Evidentia.Modules.Evidences.PublicApi;

namespace Evidentia.Modules.Evidences.Infrastructure.PublicApi;

internal sealed class EvidencesApi(IDbConnectionFactory dbConnectionFactory) : IEvidencesApi
{
    public async Task<IReadOnlyList<ProcessedEvidence>> GetProcessedAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        // One row per page; LEFT JOIN keeps a processed evidence whose engine found no text.
        const string sql =
            $"""
             SELECT
                 e.id AS {nameof(PageRow.Id)},
                 e.case_id AS {nameof(PageRow.CaseId)},
                 e.type::text AS {nameof(PageRow.Type)},
                 e.file_name AS {nameof(PageRow.FileName)},
                 e.sha256 AS {nameof(PageRow.Sha256)},
                 p.number AS {nameof(PageRow.Number)},
                 p.text AS {nameof(PageRow.Text)}
             FROM evidences.evidences e
             LEFT JOIN evidences.evidence_pages p ON p.evidence_id = e.id
             WHERE e.case_id = @CaseId
               AND e.status = 'processed'
             ORDER BY e.created_at, e.id, p.number
             """;

        IEnumerable<PageRow> rows = await connection.QueryAsync<PageRow>(
            new CommandDefinition(sql, new { CaseId = caseId }, cancellationToken: cancellationToken));

        return
        [
            .. rows
                .GroupBy(row => row.Id)
                .Select(evidence =>
                {
                    PageRow first = evidence.First();

                    return new ProcessedEvidence(
                        first.Id,
                        first.CaseId,
                        first.Type,
                        first.FileName,
                        first.Sha256,
                        [.. evidence.Where(row => row.Number is not null).Select(row => new EvidencePageText(row.Number!.Value, row.Text!))]);
                }),
        ];
    }

    public async Task<int> CountProcessedAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT count(*)::int
            FROM evidences.evidences e
            WHERE e.case_id = @CaseId
              AND e.status = 'processed'
            """;

        return await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(sql, new { CaseId = caseId }, cancellationToken: cancellationToken));
    }

    private sealed record PageRow(Guid Id, Guid CaseId, string Type, string FileName, string Sha256, int? Number, string? Text);
}

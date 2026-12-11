using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.GetCaseEvidences;

public sealed class GetCaseEvidencesQueryHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCaseEvidencesQuery, IReadOnlyList<EvidenceSummaryResponse>>
{
    public async Task<Result<IReadOnlyList<EvidenceSummaryResponse>>> Handle(
        GetCaseEvidencesQuery query,
        CancellationToken cancellationToken)
    {
        // The case belongs to another module: its rule is asked through ICaseAccessChecker, never
        // by reading the cases schema from here.
        if (!await caseAccessChecker.CanAccessAsync(query.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure<IReadOnlyList<EvidenceSummaryResponse>>(EvidenceErrors.CaseNotFound(query.CaseId));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 e.id AS {nameof(EvidenceRow.Id)},
                 e.case_id AS {nameof(EvidenceRow.CaseId)},
                 e.type::text AS {nameof(EvidenceRow.Type)},
                 e.file_name AS {nameof(EvidenceRow.FileName)},
                 e.sha256 AS {nameof(EvidenceRow.Sha256)},
                 e.status::text AS {nameof(EvidenceRow.Status)},
                 CASE WHEN e.status = 'processed' THEN
                     (SELECT count(*)::int FROM evidences.evidence_pages p WHERE p.evidence_id = e.id)
                 END AS {nameof(EvidenceRow.PageCount)}
             FROM evidences.evidences e
             WHERE e.case_id = @CaseId
             ORDER BY e.created_at, e.id
             """;

        IEnumerable<EvidenceRow> rows = await connection.QueryAsync<EvidenceRow>(
            new CommandDefinition(sql, query, cancellationToken: cancellationToken));

        return rows
            .Select(row => new EvidenceSummaryResponse(
                row.Id,
                row.CaseId,
                row.Type,
                row.FileName,
                row.Sha256,
                row.Status,
                row.PageCount is int pages ? new EvidenceMetadataResponse(pages) : null))
            .ToList();
    }

    private sealed record EvidenceRow(
        Guid Id,
        Guid CaseId,
        string Type,
        string FileName,
        string Sha256,
        string Status,
        int? PageCount);
}

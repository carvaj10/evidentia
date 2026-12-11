using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidence;

public sealed class GetEvidenceQueryHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetEvidenceQuery, EvidenceResponse>
{
    public async Task<Result<EvidenceResponse>> Handle(GetEvidenceQuery query, CancellationToken cancellationToken)
    {
        if (!await caseAccessChecker.CanAccessAsync(query.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure<EvidenceResponse>(EvidenceErrors.CaseNotFound(query.CaseId));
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
                 pages.text AS {nameof(EvidenceRow.ExtractedText)},
                 pages.count AS {nameof(EvidenceRow.PageCount)}
             FROM evidences.evidences e
             LEFT JOIN LATERAL (
                 SELECT string_agg(p.text, E'\n\n' ORDER BY p.number) AS text, count(*)::int AS count
                 FROM evidences.evidence_pages p
                 WHERE p.evidence_id = e.id
             ) pages ON e.status = 'processed'
             WHERE e.id = @EvidenceId
               AND e.case_id = @CaseId
             """;

        EvidenceRow? row = await connection.QuerySingleOrDefaultAsync<EvidenceRow>(
            new CommandDefinition(sql, query, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<EvidenceResponse>(EvidenceErrors.NotFound(query.EvidenceId));
        }

        return new EvidenceResponse(
            row.Id,
            row.CaseId,
            row.Type,
            row.FileName,
            row.Sha256,
            row.Status,
            row.ExtractedText,
            row.PageCount is int pages ? new EvidenceMetadataResponse(pages) : null);
    }

    private sealed record EvidenceRow(
        Guid Id,
        Guid CaseId,
        string Type,
        string FileName,
        string Sha256,
        string Status,
        string? ExtractedText,
        int? PageCount);
}

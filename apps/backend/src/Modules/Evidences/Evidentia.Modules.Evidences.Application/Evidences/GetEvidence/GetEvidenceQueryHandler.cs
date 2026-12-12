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

        // The pages only count once the evidence is processed: a retried extraction replaces them.
        const string sql =
            $"""
             SELECT
                 e.id AS {nameof(EvidenceRow.Id)},
                 e.case_id AS {nameof(EvidenceRow.CaseId)},
                 e.type::text AS {nameof(EvidenceRow.Type)},
                 e.file_name AS {nameof(EvidenceRow.FileName)},
                 e.content_type AS {nameof(EvidenceRow.ContentType)},
                 e.size_bytes AS {nameof(EvidenceRow.SizeBytes)},
                 e.sha256 AS {nameof(EvidenceRow.Sha256)},
                 e.status::text AS {nameof(EvidenceRow.Status)},
                 e.failure_code AS {nameof(EvidenceRow.FailureCode)},
                 e.status = 'processed' AS {nameof(EvidenceRow.IsProcessed)},
                 e.created_at AS {nameof(EvidenceRow.CreatedAt)},
                 e.updated_at AS {nameof(EvidenceRow.UpdatedAt)}
             FROM evidences.evidences e
             WHERE e.id = @EvidenceId
               AND e.case_id = @CaseId;

             SELECT
                 p.number AS {nameof(EvidencePageResponse.Number)},
                 p.text AS {nameof(EvidencePageResponse.Text)}
             FROM evidences.evidence_pages p
             JOIN evidences.evidences e ON e.id = p.evidence_id
             WHERE p.evidence_id = @EvidenceId
               AND e.case_id = @CaseId
               AND e.status = 'processed'
             ORDER BY p.number;
             """;

        await using SqlMapper.GridReader results = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, query, cancellationToken: cancellationToken));

        EvidenceRow? row = await results.ReadSingleOrDefaultAsync<EvidenceRow>();
        List<EvidencePageResponse> pages = [.. await results.ReadAsync<EvidencePageResponse>()];

        if (row is null)
        {
            return Result.Failure<EvidenceResponse>(EvidenceErrors.NotFound(query.EvidenceId));
        }

        return new EvidenceResponse(
            row.Id,
            row.CaseId,
            row.Type,
            row.FileName,
            row.ContentType,
            row.SizeBytes,
            row.Sha256,
            row.Status,
            row.FailureCode,
            pages.Count > 0 ? string.Join("\n\n", pages.Select(p => p.Text)) : null,
            pages,
            row.IsProcessed ? new EvidenceMetadataResponse(pages.Count) : null,
            row.CreatedAt,
            row.UpdatedAt);
    }

    private sealed record EvidenceRow(
        Guid Id,
        Guid CaseId,
        string Type,
        string FileName,
        string ContentType,
        long SizeBytes,
        string Sha256,
        string Status,
        string? FailureCode,
        bool IsProcessed,
        DateTime CreatedAt,
        DateTime UpdatedAt);
}

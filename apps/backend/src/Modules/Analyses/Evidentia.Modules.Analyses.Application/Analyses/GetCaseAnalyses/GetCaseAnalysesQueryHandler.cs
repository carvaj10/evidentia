using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;

namespace Evidentia.Modules.Analyses.Application.Analyses.GetCaseAnalyses;

public sealed class GetCaseAnalysesQueryHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCaseAnalysesQuery, CaseAnalysesResponse>
{
    public async Task<Result<CaseAnalysesResponse>> Handle(GetCaseAnalysesQuery query, CancellationToken cancellationToken)
    {
        if (!await caseAccessChecker.CanAccessAsync(query.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure<CaseAnalysesResponse>(AnalysisRunErrors.CaseNotFound(query.CaseId));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        // Case analyses of one run share created_at; the id (UUID v7) keeps the engine's order.
        const string sql =
            $"""
             SELECT
                 r.id AS {nameof(AnalysisRunResponse.Id)},
                 r.status::text AS {nameof(AnalysisRunResponse.Status)},
                 r.step::text AS {nameof(AnalysisRunResponse.Step)},
                 r.documents_analyzed AS {nameof(AnalysisRunResponse.DocumentsAnalyzed)},
                 r.documents_total AS {nameof(AnalysisRunResponse.DocumentsTotal)},
                 r.failure_code AS {nameof(AnalysisRunResponse.FailureCode)},
                 r.created_at AS {nameof(AnalysisRunResponse.CreatedAt)},
                 r.updated_at AS {nameof(AnalysisRunResponse.UpdatedAt)}
             FROM analyses.analysis_runs r
             WHERE r.case_id = @CaseId
             ORDER BY r.created_at DESC, r.id DESC
             LIMIT 1;

             SELECT
                 a.id AS {nameof(AnalysisRow.Id)},
                 a.case_id AS {nameof(AnalysisRow.CaseId)},
                 a.scope::text AS {nameof(AnalysisRow.Scope)},
                 a.evidence_id AS {nameof(AnalysisRow.EvidenceId)},
                 a.agent::text AS {nameof(AnalysisRow.Agent)},
                 a.summary AS {nameof(AnalysisRow.Summary)},
                 a.confidence AS {nameof(AnalysisRow.Confidence)},
                 a.findings::text AS {nameof(AnalysisRow.Findings)},
                 a.contradictions::text AS {nameof(AnalysisRow.Contradictions)},
                 a.timeline::text AS {nameof(AnalysisRow.Timeline)},
                 a.gaps::text AS {nameof(AnalysisRow.Gaps)},
                 a.stale AS {nameof(AnalysisRow.Stale)},
                 a.created_at AS {nameof(AnalysisRow.CreatedAt)}
             FROM analyses.analyses a
             WHERE a.case_id = @CaseId
               AND (a.scope = 'document'
                    OR a.run_id = (SELECT c.run_id
                                   FROM analyses.analyses c
                                   WHERE c.case_id = @CaseId AND c.scope = 'case'
                                   ORDER BY c.created_at DESC, c.id DESC
                                   LIMIT 1))
             ORDER BY a.scope = 'case', a.created_at, a.id;
             """;

        await using SqlMapper.GridReader results = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, new { query.CaseId }, cancellationToken: cancellationToken));

        AnalysisRunResponse? latestRun = await results.ReadSingleOrDefaultAsync<AnalysisRunResponse>();
        IEnumerable<AnalysisRow> rows = await results.ReadAsync<AnalysisRow>();

        return new CaseAnalysesResponse(latestRun, [.. rows.Select(ToResponse)]);
    }

    private static AnalysisResponse ToResponse(AnalysisRow row) =>
        new(
            row.Id,
            row.CaseId,
            row.Scope,
            row.EvidenceId,
            row.Agent,
            row.Summary,
            [.. AnalysisJson.Deserialize<List<Finding>>(row.Findings)
                .Select(f => new FindingResponse(f.Title, f.Detail, f.Severity, EvidenceIds(f.Citations), f.Citations))],
            [.. AnalysisJson.Deserialize<List<Contradiction>>(row.Contradictions)
                .Select(c => new ContradictionResponse(c.StatementA, c.StatementB, c.Explanation, EvidenceIds(c.Citations), c.Citations))],
            [.. AnalysisJson.Deserialize<List<TimelineEvent>>(row.Timeline)
                .Select(e => new TimelineEventResponse(e.Timestamp, e.Description, FirstEvidenceId(e.Citations), e.Citations))],
            AnalysisJson.Deserialize<List<Gap>>(row.Gaps),
            row.Stale,
            row.Confidence,
            row.CreatedAt);

    private static List<Guid> EvidenceIds(IReadOnlyList<Citation> citations) =>
        [.. citations.Where(c => c.EvidenceId is not null).Select(c => c.EvidenceId!.Value).Distinct()];

    private static Guid? FirstEvidenceId(IReadOnlyList<Citation> citations) =>
        citations.Select(c => c.EvidenceId).FirstOrDefault(id => id is not null);

    private sealed record AnalysisRow(
        Guid Id,
        Guid CaseId,
        string Scope,
        Guid? EvidenceId,
        string Agent,
        string? Summary,
        double? Confidence,
        string Findings,
        string Contradictions,
        string Timeline,
        string Gaps,
        bool Stale,
        DateTime CreatedAt);
}

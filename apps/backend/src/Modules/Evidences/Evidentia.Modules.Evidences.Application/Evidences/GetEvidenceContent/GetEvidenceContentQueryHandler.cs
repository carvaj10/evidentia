using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.GetEvidenceContent;

public sealed class GetEvidenceContentQueryHandler(
    ICaseAccessChecker caseAccessChecker,
    ICurrentUser currentUser,
    IDbConnectionFactory dbConnectionFactory,
    IFileStorage fileStorage)
    : IQueryHandler<GetEvidenceContentQuery, EvidenceContentResponse>
{
    public async Task<Result<EvidenceContentResponse>> Handle(GetEvidenceContentQuery query, CancellationToken cancellationToken)
    {
        if (!await caseAccessChecker.CanAccessAsync(query.CaseId, currentUser.UserId, currentUser.Email, cancellationToken))
        {
            return Result.Failure<EvidenceContentResponse>(EvidenceErrors.CaseNotFound(query.CaseId));
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT
                 e.storage_path AS {nameof(EvidenceFileRow.StoragePath)},
                 e.content_type AS {nameof(EvidenceFileRow.ContentType)},
                 e.file_name AS {nameof(EvidenceFileRow.FileName)}
             FROM evidences.evidences e
             WHERE e.id = @EvidenceId
               AND e.case_id = @CaseId
             """;

        EvidenceFileRow? file = await connection.QuerySingleOrDefaultAsync<EvidenceFileRow>(
            new CommandDefinition(sql, query, cancellationToken: cancellationToken));

        if (file is null)
        {
            return Result.Failure<EvidenceContentResponse>(EvidenceErrors.NotFound(query.EvidenceId));
        }

        Stream? content = await fileStorage.OpenReadAsync(file.StoragePath, cancellationToken);

        if (content is null)
        {
            return Result.Failure<EvidenceContentResponse>(EvidenceErrors.FileMissing(query.EvidenceId));
        }

        return new EvidenceContentResponse(content, file.ContentType, file.FileName);
    }

    private sealed record EvidenceFileRow(string StoragePath, string ContentType, string FileName);
}

using System.Data.Common;
using Dapper;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Data;
using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Cases;

namespace Evidentia.Modules.Cases.Infrastructure.Authorization;

// ICaseAccessChecker for the rest of the system (SignalR hub, other modules), with the same rule
// as the case queries (CaseAccessSql).
internal sealed class CaseAccessChecker(IDbConnectionFactory dbConnectionFactory) : ICaseAccessChecker
{
    public async Task<bool> CanAccessAsync(Guid caseId, Guid userId, string email, CancellationToken cancellationToken = default)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
             SELECT EXISTS (
                 SELECT 1
                 FROM cases.cases c
                 WHERE c.id = @CaseId
                   AND {CaseAccessSql.VisibleToUser})
             """;

        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                sql,
                new { CaseId = caseId, UserId = userId, Email = EmailAddress.Normalize(email) },
                cancellationToken: cancellationToken));
    }
}

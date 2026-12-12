using System.Data.Common;
using Evidentia.Common.Application.Data;
using Npgsql;

namespace Evidentia.Common.Infrastructure.Data;

// Single shared database (one schema per module): every Dapper query opens its connection from
// the application-wide NpgsqlDataSource.
internal sealed class DbConnectionFactory(NpgsqlDataSource dataSource) : IDbConnectionFactory
{
    public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
        await dataSource.OpenConnectionAsync(cancellationToken);
}

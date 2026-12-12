using System.Data.Common;
using Evidentia.Modules.Reports.Application.Abstractions.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Evidentia.Modules.Reports.Infrastructure.Database;

// Final PDF report built from the reporter agent.
// Own schema "reports" in the shared database. Every entity configuration is applied
// explicitly here (one line each), so the module's full list of tables is visible in one place.
public sealed class ReportsDbContext(DbContextOptions<ReportsDbContext> options)
    : DbContext(options), IReportsUnitOfWork
{
    public async Task<DbTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await Database.BeginTransactionAsync(cancellationToken);

        return transaction.GetDbTransaction();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Reports);
    }
}

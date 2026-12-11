using System.Data.Common;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Analyses.Infrastructure.Analyses;
using Evidentia.Modules.Analyses.Infrastructure.AnalysisRuns;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Evidentia.Modules.Analyses.Infrastructure.Database;

// AI agent analyses through the AI Engine.
// Own schema "analyses" in the shared database. Every entity configuration is applied
// explicitly here (one line each), so the module's full list of tables is visible in one place.
public sealed class AnalysesDbContext(DbContextOptions<AnalysesDbContext> options)
    : DbContext(options), IAnalysesUnitOfWork
{
    internal DbSet<Analysis> Analyses => Set<Analysis>();

    internal DbSet<AnalysisRun> AnalysisRuns => Set<AnalysisRun>();

    public async Task<DbTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await Database.BeginTransactionAsync(cancellationToken);

        return transaction.GetDbTransaction();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Analyses);

        modelBuilder.ApplyConfiguration(new AnalysisRunConfiguration());
        modelBuilder.ApplyConfiguration(new AnalysisConfiguration());
    }
}

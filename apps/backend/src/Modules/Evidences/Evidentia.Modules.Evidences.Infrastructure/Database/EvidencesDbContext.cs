using System.Data.Common;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.Evidences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Evidentia.Modules.Evidences.Infrastructure.Database;

// Evidence files: upload to storage and extraction through the Document Engine.
// Own schema "evidences" in the shared database. Every entity configuration is applied
// explicitly here (one line each), so the module's full list of tables is visible in one place.
public sealed class EvidencesDbContext(DbContextOptions<EvidencesDbContext> options)
    : DbContext(options), IEvidencesUnitOfWork
{
    internal DbSet<Evidence> Evidences => Set<Evidence>();

    public async Task<DbTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await Database.BeginTransactionAsync(cancellationToken);

        return transaction.GetDbTransaction();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Evidences);

        modelBuilder.ApplyConfiguration(new EvidenceConfiguration());
    }
}

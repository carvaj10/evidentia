using System.Data.Common;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.Infrastructure.Cases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Evidentia.Modules.Cases.Infrastructure.Database;

// Dispute cases: data, parties, status, ownership and invited members.
// Own schema "cases" in the shared database. Every entity configuration is applied
// explicitly here (one line each), so the module's full list of tables is visible in one place.
public sealed class CasesDbContext(DbContextOptions<CasesDbContext> options)
    : DbContext(options), ICasesUnitOfWork
{
    internal DbSet<Case> Cases => Set<Case>();

    internal DbSet<CaseMember> CaseMembers => Set<CaseMember>();

    public async Task<DbTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await Database.BeginTransactionAsync(cancellationToken);

        return transaction.GetDbTransaction();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Cases);

        modelBuilder.ApplyConfiguration(new CaseConfiguration());
        modelBuilder.ApplyConfiguration(new CaseMemberConfiguration());
    }
}

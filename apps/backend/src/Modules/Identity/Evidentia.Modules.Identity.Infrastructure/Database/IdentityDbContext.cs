using System.Data.Common;
using Evidentia.Modules.Identity.Application.Abstractions.Data;
using Evidentia.Modules.Identity.Domain.Users;
using Evidentia.Modules.Identity.Infrastructure.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Evidentia.Modules.Identity.Infrastructure.Database;

// Users: Google sign-in and role (client or Evidentia team).
// Own schema "identity" in the shared database. Every entity configuration is applied
// explicitly here (one line each), so the module's full list of tables is visible in one place.
public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : DbContext(options), IIdentityUnitOfWork
{
    internal DbSet<User> Users => Set<User>();

    public async Task<DbTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await Database.BeginTransactionAsync(cancellationToken);

        return transaction.GetDbTransaction();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Identity);

        modelBuilder.ApplyConfiguration(new UserConfiguration());
    }
}

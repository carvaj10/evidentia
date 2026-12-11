using Evidentia.Modules.Identity.Domain.Users;
using Evidentia.Modules.Identity.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Evidentia.Modules.Identity.Infrastructure.Design;

// Used only by `dotnet ef` (migrations): builds the DbContext without starting the API host
// (Redis, Wolverine...). Keep it in sync with IdentityModule: same schema and native enum mappings.
public sealed class IdentityDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<IdentityDbContext> options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql("Host=localhost;Database=designtime", npgsql =>
            {
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Identity);
                npgsql.MapEnum<UserRole>("user_role", Schemas.Identity);
            })
            .UseSnakeCaseNamingConvention()
            .Options;

        return new IdentityDbContext(options);
    }
}

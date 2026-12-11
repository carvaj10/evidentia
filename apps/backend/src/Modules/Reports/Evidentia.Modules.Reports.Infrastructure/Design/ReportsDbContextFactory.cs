using Evidentia.Modules.Reports.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Evidentia.Modules.Reports.Infrastructure.Design;

// Used only by `dotnet ef` (migrations): builds the DbContext without starting the API host
// (Redis, Wolverine...). Keep it in sync with ReportsModule: same schema and native enum mappings.
public sealed class ReportsDbContextFactory : IDesignTimeDbContextFactory<ReportsDbContext>
{
    public ReportsDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<ReportsDbContext> options = new DbContextOptionsBuilder<ReportsDbContext>()
            .UseNpgsql("Host=localhost;Database=designtime", npgsql =>
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Reports))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ReportsDbContext(options);
    }
}

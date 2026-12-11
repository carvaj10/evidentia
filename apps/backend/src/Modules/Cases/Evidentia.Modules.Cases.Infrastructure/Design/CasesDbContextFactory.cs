using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Evidentia.Modules.Cases.Infrastructure.Design;

// Used only by `dotnet ef` (migrations): builds the DbContext without starting the API host
// (Redis, Wolverine...). Keep it in sync with CasesModule: same schema and native enum mappings.
public sealed class CasesDbContextFactory : IDesignTimeDbContextFactory<CasesDbContext>
{
    public CasesDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<CasesDbContext> options = new DbContextOptionsBuilder<CasesDbContext>()
            .UseNpgsql("Host=localhost;Database=designtime", npgsql =>
            {
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Cases);
                npgsql.MapEnum<CaseStatus>("case_status", Schemas.Cases);
            })
            .UseSnakeCaseNamingConvention()
            .Options;

        return new CasesDbContext(options);
    }
}

using Evidentia.Modules.Analyses.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Evidentia.Modules.Analyses.Infrastructure.Design;

// Used only by `dotnet ef` (migrations): builds the DbContext without starting the API host
// (Redis, Wolverine...). Keep it in sync with AnalysesModule: same schema and native enum mappings.
public sealed class AnalysesDbContextFactory : IDesignTimeDbContextFactory<AnalysesDbContext>
{
    public AnalysesDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<AnalysesDbContext> options = new DbContextOptionsBuilder<AnalysesDbContext>()
            .UseNpgsql("Host=localhost;Database=designtime", npgsql =>
            {
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Analyses);
                AnalysesModule.MapEnums(npgsql);
            })
            .UseSnakeCaseNamingConvention()
            .Options;

        return new AnalysesDbContext(options);
    }
}

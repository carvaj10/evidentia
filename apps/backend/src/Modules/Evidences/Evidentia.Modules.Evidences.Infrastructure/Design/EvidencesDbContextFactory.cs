using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Evidentia.Modules.Evidences.Infrastructure.Design;

// Used only by `dotnet ef` (migrations): builds the DbContext without starting the API host
// (Redis, Wolverine...). Keep it in sync with EvidencesModule: same schema and native enum mappings.
public sealed class EvidencesDbContextFactory : IDesignTimeDbContextFactory<EvidencesDbContext>
{
    public EvidencesDbContext CreateDbContext(string[] args)
    {
        DbContextOptions<EvidencesDbContext> options = new DbContextOptionsBuilder<EvidencesDbContext>()
            .UseNpgsql("Host=localhost;Database=designtime", npgsql =>
            {
                npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Evidences);
                npgsql.MapEnum<EvidenceType>("evidence_type", Schemas.Evidences);
                npgsql.MapEnum<EvidenceStatus>("evidence_status", Schemas.Evidences);
            })
            .UseSnakeCaseNamingConvention()
            .Options;

        return new EvidencesDbContext(options);
    }
}

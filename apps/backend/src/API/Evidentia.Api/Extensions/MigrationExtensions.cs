using Evidentia.Modules.Analyses.Infrastructure.Database;
using Evidentia.Modules.Cases.Infrastructure.Database;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Evidentia.Modules.Identity.Infrastructure.Database;
using Evidentia.Modules.Reports.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Evidentia.Api.Extensions;

// One shared database: each module's DbContext migrates its own schema, once, on every start.
// A new module's DbContext must be added here.
internal static partial class MigrationExtensions
{
    internal static async Task ApplyMigrationsAsync(this WebApplication app)
    {
        using IServiceScope scope = app.Services.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        ILogger logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(MigrationExtensions));

        await ApplyMigrationAsync<IdentityDbContext>(services, logger);
        await ApplyMigrationAsync<CasesDbContext>(services, logger);
        await ApplyMigrationAsync<EvidencesDbContext>(services, logger);
        await ApplyMigrationAsync<AnalysesDbContext>(services, logger);
        await ApplyMigrationAsync<ReportsDbContext>(services, logger);

        // The shared data source may have opened a connection (and cached the database's types)
        // before a migration created a native enum: without the refresh, a Dapper query that
        // selects that enum column fails with "DataTypeName '-.-'".
        await services.GetRequiredService<NpgsqlDataSource>().ReloadTypesAsync();
    }

    private static async Task ApplyMigrationAsync<TDbContext>(IServiceProvider services, ILogger logger)
        where TDbContext : DbContext
    {
        TDbContext context = services.GetRequiredService<TDbContext>();

        // A module without entities yet has no migrations: nothing to apply.
        if (!context.Database.GetMigrations().Any())
        {
            LogNoMigrations(logger, typeof(TDbContext).Name);
            return;
        }

        await context.Database.MigrateAsync();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{DbContext} has no migrations yet - skipped")]
    private static partial void LogNoMigrations(ILogger logger, string dbContext);
}

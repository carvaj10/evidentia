using Evidentia.Common.Infrastructure.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Evidentia.Common.Infrastructure.Database;

public static class ModuleDbContextExtensions
{
    // Registers a module's DbContext with the conventions every module shares: the single
    // database, its own schema (also for its migrations history table), snake_case names and the
    // domain-event + audit interceptors. configureNpgsql is where a module maps its native
    // Postgres enums (npgsql.MapEnum<T>(schema: Schemas.X)).
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        string connectionString,
        string schema,
        Action<NpgsqlDbContextOptionsBuilder>? configureNpgsql = null)
        where TContext : DbContext
    {
        services.AddDbContext<TContext>((sp, options) =>
            options
                .UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema);
                    configureNpgsql?.Invoke(npgsql);
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(
                    sp.GetRequiredService<PublishDomainEventsInterceptor>(),
                    sp.GetRequiredService<AuditableEntitySaveChangesInterceptor>()));

        return services;
    }
}

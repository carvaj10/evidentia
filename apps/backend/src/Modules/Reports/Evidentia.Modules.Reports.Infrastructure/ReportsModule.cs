using Evidentia.Common.Infrastructure.Database;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Modules.Reports.Application.Abstractions.Data;
using Evidentia.Modules.Reports.Infrastructure.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Evidentia.Modules.Reports.Infrastructure;

public static class ReportsModule
{
    public static IServiceCollection AddReportsModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddPersistence(configuration);

        return services;
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("Database")!;

        services.AddModuleDbContext<ReportsDbContext>(connectionString, Schemas.Reports);

        services.AddScoped<IReportsUnitOfWork>(sp => sp.GetRequiredService<ReportsDbContext>());
    }
}

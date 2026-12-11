using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Infrastructure.Database;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Modules.Cases.Application.Abstractions.Data;
using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.Infrastructure.Authorization;
using Evidentia.Modules.Cases.Infrastructure.Cases;
using Evidentia.Modules.Cases.Infrastructure.Database;
using Evidentia.Modules.Cases.Infrastructure.PublicApi;
using Evidentia.Modules.Cases.PublicApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Evidentia.Modules.Cases.Infrastructure;

public static class CasesModule
{
    public static IServiceCollection AddCasesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddPersistence(configuration);

        services.AddScoped<ICaseAccessChecker, CaseAccessChecker>();
        services.AddScoped<ICasesApi, CasesApi>();

        return services;
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("Database")!;

        services.AddModuleDbContext<CasesDbContext>(connectionString, Schemas.Cases, npgsql =>
            npgsql.MapEnum<CaseStatus>("case_status", Schemas.Cases));

        services.AddScoped<ICasesUnitOfWork>(sp => sp.GetRequiredService<CasesDbContext>());
        services.AddScoped<ICaseRepository, CaseRepository>();
    }
}

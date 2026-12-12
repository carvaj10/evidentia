using Evidentia.Common.Infrastructure.Database;
using Evidentia.Common.Infrastructure.Http;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Modules.Analyses.Application.Abstractions.AiEngine;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Analyses.Infrastructure.AiEngine;
using Evidentia.Modules.Analyses.Infrastructure.Analyses;
using Evidentia.Modules.Analyses.Infrastructure.AnalysisRuns;
using Evidentia.Modules.Analyses.Infrastructure.Database;
using Evidentia.Modules.Analyses.Infrastructure.PublicApi;
using Evidentia.Modules.Analyses.PublicApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Evidentia.Modules.Analyses.Infrastructure;

public static class AnalysesModule
{
    public static IServiceCollection AddAnalysesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddPersistence(configuration);

        services.AddAiEngine(configuration);

        return services;
    }

    // Native PostgreSQL enums of the schema. Design/AnalysesDbContextFactory uses the same list.
    internal static void MapEnums(NpgsqlDbContextOptionsBuilder npgsql)
    {
        npgsql.MapEnum<AnalysisScope>("analysis_scope", Schemas.Analyses);
        npgsql.MapEnum<AnalysisAgent>("analysis_agent", Schemas.Analyses);
        npgsql.MapEnum<AnalysisRunStatus>("analysis_run_status", Schemas.Analyses);
        npgsql.MapEnum<AnalysisRunStep>("analysis_run_step", Schemas.Analyses);
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("Database")!;

        services.AddModuleDbContext<AnalysesDbContext>(connectionString, Schemas.Analyses, MapEnums);

        services.AddScoped<IAnalysesUnitOfWork>(sp => sp.GetRequiredService<AnalysesDbContext>());
        services.AddScoped<IAnalysisRunRepository, AnalysisRunRepository>();
        services.AddScoped<IAnalysisRepository, AnalysisRepository>();
        services.AddScoped<IAnalysesApi, AnalysesApi>();
    }

    private static void AddAiEngine(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiEngineOptions>()
            .Bind(configuration.GetSection(AiEngineOptions.SectionName))
            .Validate(
                options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https",
                "Analyses:AiEngine:BaseUrl must be an absolute http(s) URL.")
            .Validate(
                options => options.TimeoutSeconds > 0 && TimeSpan.FromSeconds(options.TimeoutSeconds) < EngineHttpClientExtensions.MaxCallDuration,
                "Analyses:AiEngine:TimeoutSeconds must be positive and under 14 minutes.")
            .ValidateOnStart();

        // Every attempt runs the agents again (and pays for them): retry once.
        services.AddEngineHttpClient<IAiEngineClient, AiEngineClient>(sp =>
        {
            AiEngineOptions options = sp.GetRequiredService<IOptions<AiEngineOptions>>().Value;

            return new EngineHttpClientSettings(
                new Uri(options.BaseUrl),
                TimeSpan.FromSeconds(options.TimeoutSeconds),
                MaxRetryAttempts: 1);
        });
    }
}

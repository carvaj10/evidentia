using Evidentia.Common.Infrastructure.Database;
using Evidentia.Common.Infrastructure.Http;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Evidentia.Modules.Evidences.Infrastructure.DocumentEngine;
using Evidentia.Modules.Evidences.Infrastructure.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Evidentia.Modules.Evidences.Infrastructure;

public static class EvidencesModule
{
    public static IServiceCollection AddEvidencesModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddPersistence(configuration);

        services.AddDocumentEngine(configuration);

        return services;
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("Database")!;

        services.AddModuleDbContext<EvidencesDbContext>(connectionString, Schemas.Evidences, npgsql =>
        {
            npgsql.MapEnum<EvidenceType>("evidence_type", Schemas.Evidences);
            npgsql.MapEnum<EvidenceStatus>("evidence_status", Schemas.Evidences);
        });

        services.AddScoped<IEvidencesUnitOfWork>(sp => sp.GetRequiredService<EvidencesDbContext>());
        services.AddScoped<IEvidenceRepository, EvidenceRepository>();
        services.AddScoped<IEvidencesApi, EvidencesApi>();
    }

    private static void AddDocumentEngine(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DocumentEngineOptions>()
            .Bind(configuration.GetSection(DocumentEngineOptions.SectionName))
            .Validate(
                options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https",
                "Evidences:DocumentEngine:BaseUrl must be an absolute http(s) URL.")
            .Validate(
                options => options.TimeoutSeconds > 0 && TimeSpan.FromSeconds(options.TimeoutSeconds) < EngineHttpClientExtensions.MaxCallDuration,
                "Evidences:DocumentEngine:TimeoutSeconds must be positive and under 14 minutes.")
            .ValidateOnStart();

        services.AddSingleton<IEvidenceExtractionSettings, EvidenceExtractionSettings>();

        // Reading a large scanned PDF can take minutes. Extracting twice is harmless: retry twice.
        services.AddEngineHttpClient<IDocumentEngineClient, DocumentEngineClient>(sp =>
        {
            DocumentEngineOptions options = sp.GetRequiredService<IOptions<DocumentEngineOptions>>().Value;

            return new EngineHttpClientSettings(
                new Uri(options.BaseUrl),
                TimeSpan.FromSeconds(options.TimeoutSeconds),
                MaxRetryAttempts: 2);
        });
    }
}

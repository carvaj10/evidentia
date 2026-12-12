using Evidentia.Common.Application.Storage;
using Evidentia.Common.Infrastructure.Aws;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Evidentia.Common.Infrastructure.Storage;

internal static class StorageConfiguration
{
    // Picks the IFileStorage implementation from Storage:Provider. S3 needs AddAws first.
    internal static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(StorageOptions.SectionName);
        services.Configure<StorageOptions>(section);

        StorageProvider provider = section.GetValue(nameof(StorageOptions.Provider), StorageProvider.Local);

        if (provider == StorageProvider.S3)
        {
            services.AddOptions<AwsOptions>()
                .Validate(
                    options => !string.IsNullOrWhiteSpace(options.S3.BucketName),
                    "Aws:S3:BucketName is required when Storage:Provider is S3.")
                .ValidateOnStart();

            services.TryAddSingleton<IFileStorage, S3FileStorage>();
        }
        else
        {
            services.TryAddSingleton<IFileStorage, LocalFileStorage>();
        }

        return services;
    }
}

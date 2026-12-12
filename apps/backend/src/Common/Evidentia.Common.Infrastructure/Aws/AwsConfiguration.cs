using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.SimpleEmailV2;
using Amazon.SimpleNotificationService;
using Evidentia.Common.Application.Notifications;
using Evidentia.Common.Infrastructure.Notifications;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.Infrastructure.Aws;

internal static class AwsConfiguration
{
    // The clients are singletons created on first use, and the SDK resolves credentials on the
    // first call: an API that never sends email nor uses S3 needs no AWS credentials at all.
    internal static IServiceCollection AddAws(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AwsOptions>()
            .Bind(configuration.GetSection(AwsOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.Region), "Aws:Region is required.")
            .Validate(
                options => string.IsNullOrWhiteSpace(options.AccessKey) == string.IsNullOrWhiteSpace(options.SecretKey),
                "Aws:AccessKey and Aws:SecretKey go together: set both, or neither to use the default AWS credential chain.")
            .Validate(
                options => options.Sns.SmsType is "Transactional" or "Promotional",
                "Aws:Sns:SmsType must be Transactional or Promotional.")
            .ValidateOnStart();

        services.TryAddSingleton<IAmazonS3>(sp => CreateClient(sp, (credentials, region) => credentials is null
            ? new AmazonS3Client(new AmazonS3Config { RegionEndpoint = region })
            : new AmazonS3Client(credentials, new AmazonS3Config { RegionEndpoint = region })));

        services.TryAddSingleton<IAmazonSimpleEmailServiceV2>(sp => CreateClient(sp, (credentials, region) => credentials is null
            ? new AmazonSimpleEmailServiceV2Client(new AmazonSimpleEmailServiceV2Config { RegionEndpoint = region })
            : new AmazonSimpleEmailServiceV2Client(credentials, new AmazonSimpleEmailServiceV2Config { RegionEndpoint = region })));

        services.TryAddSingleton<IAmazonSimpleNotificationService>(sp => CreateClient(sp, (credentials, region) => credentials is null
            ? new AmazonSimpleNotificationServiceClient(new AmazonSimpleNotificationServiceConfig { RegionEndpoint = region })
            : new AmazonSimpleNotificationServiceClient(credentials, new AmazonSimpleNotificationServiceConfig { RegionEndpoint = region })));

        services.TryAddSingleton<IEmailSender, SesEmailSender>();
        services.TryAddSingleton<ISmsSender, SnsSmsSender>();

        return services;
    }

    private static TClient CreateClient<TClient>(
        IServiceProvider serviceProvider,
        Func<AWSCredentials?, RegionEndpoint, TClient> create)
    {
        AwsOptions options = serviceProvider.GetRequiredService<IOptions<AwsOptions>>().Value;

        AWSCredentials? credentials = string.IsNullOrWhiteSpace(options.AccessKey)
            ? null
            : new BasicAWSCredentials(options.AccessKey, options.SecretKey);

        return create(credentials, RegionEndpoint.GetBySystemName(options.Region));
    }
}

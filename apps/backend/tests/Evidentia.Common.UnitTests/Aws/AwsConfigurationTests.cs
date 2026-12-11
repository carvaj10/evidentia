using Amazon.S3;
using Evidentia.Common.Application.Notifications;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Infrastructure.Aws;
using Evidentia.Common.Infrastructure.Notifications;
using Evidentia.Common.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.UnitTests.Aws;

// Registration only: building a client makes no AWS call, so no credentials or network needed.
public sealed class AwsConfigurationTests
{
    [Fact]
    public void AddFileStorage_Should_UseLocalStorage_ByDefault()
    {
        // Arrange
        using ServiceProvider provider = BuildServices([]);

        // Act
        IFileStorage storage = provider.GetRequiredService<IFileStorage>();

        // Assert
        storage.ShouldBeOfType<LocalFileStorage>();
    }

    [Fact]
    public void AddFileStorage_Should_UseS3_WhenProviderIsS3()
    {
        // Arrange
        using ServiceProvider provider = BuildServices(new()
        {
            ["Storage:Provider"] = "s3",
            ["Aws:S3:BucketName"] = "evidentia-files",
            ["Aws:AccessKey"] = "test-access-key",
            ["Aws:SecretKey"] = "test-secret-key",
        });

        // Act
        IFileStorage storage = provider.GetRequiredService<IFileStorage>();

        // Assert
        storage.ShouldBeOfType<S3FileStorage>();
        provider.GetRequiredService<IAmazonS3>().ShouldBeOfType<AmazonS3Client>();
    }

    [Fact]
    public void AddFileStorage_Should_RequireABucket_WhenProviderIsS3()
    {
        // Arrange
        using ServiceProvider provider = BuildServices(new() { ["Storage:Provider"] = "S3" });

        // Act
        OptionsValidationException exception = Should.Throw<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<AwsOptions>>().Value);

        // Assert
        exception.Message.ShouldContain("Aws:S3:BucketName");
    }

    [Theory]
    [InlineData("Aws:AccessKey")]
    [InlineData("Aws:SecretKey")]
    public void AddAws_Should_RequireBothKeys_WhenOnlyOneIsSet(string key)
    {
        // Arrange
        using ServiceProvider provider = BuildServices(new() { [key] = "value" });

        // Act
        OptionsValidationException exception = Should.Throw<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<AwsOptions>>().Value);

        // Assert
        exception.Message.ShouldContain("go together");
    }

    [Fact]
    public void AddAws_Should_RejectAnUnknownSmsType()
    {
        // Arrange
        using ServiceProvider provider = BuildServices(new() { ["Aws:Sns:SmsType"] = "Urgent" });

        // Act & Assert
        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<AwsOptions>>().Value);
    }

    [Fact]
    public void AddAws_Should_RegisterTheSenders_WithoutCredentials()
    {
        // Arrange - empty keys: the SDK's default chain, resolved on the first call, not here
        using ServiceProvider provider = BuildServices([]);

        // Act
        IEmailSender emailSender = provider.GetRequiredService<IEmailSender>();
        ISmsSender smsSender = provider.GetRequiredService<ISmsSender>();

        // Assert
        emailSender.ShouldBeOfType<SesEmailSender>();
        smsSender.ShouldBeOfType<SnsSmsSender>();
    }

    private static ServiceProvider BuildServices(Dictionary<string, string?> settings)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        IHostEnvironment hostEnvironment = Substitute.For<IHostEnvironment>();
        hostEnvironment.ContentRootPath.Returns(Path.GetTempPath());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(hostEnvironment);
        services.AddAws(configuration);
        services.AddFileStorage(configuration);

        return services.BuildServiceProvider();
    }
}

using Evidentia.Api.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Evidentia.IntegrationTests.Host;

// Pure tests of the host's configuration code: no containers and no IntegrationTestBase. They
// live here because Evidentia.Api has no unit test project.
public sealed class ConfigurationTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("evidentia-config-").FullName;

    [Fact]
    public void AddModuleConfiguration_Should_LetEnvironmentAndCommandLineOverrideModuleFiles()
    {
        // Arrange
        File.WriteAllText(
            Path.Combine(_directory, "modules.sample.json"),
            """{ "EvidentiaConfigTest": { "FromFile": "file", "FromEnv": "file", "FromArgs": "file" } }""");
        Environment.SetEnvironmentVariable("EvidentiaConfigTest__FromEnv", "env");

        try
        {
            IConfigurationBuilder builder = new ConfigurationBuilder().SetBasePath(_directory);

            // Act
            builder.AddModuleConfiguration(["sample"], "Testing", ["--EvidentiaConfigTest:FromArgs=args"]);
            IConfiguration configuration = builder.Build();

            // Assert
            configuration["EvidentiaConfigTest:FromFile"].ShouldBe("file");
            configuration["EvidentiaConfigTest:FromEnv"].ShouldBe("env");
            configuration["EvidentiaConfigTest:FromArgs"].ShouldBe("args");
        }
        finally
        {
            Environment.SetEnvironmentVariable("EvidentiaConfigTest__FromEnv", null);
        }
    }

    [Fact]
    public void AddModuleConfiguration_Should_LetTheEnvironmentAppSettingsOverrideModuleDefaults()
    {
        // Arrange - like a Google client id written in appsettings.Development.json
        File.WriteAllText(
            Path.Combine(_directory, "modules.sample.json"),
            """{ "EvidentiaConfigTest": { "FromEnvironmentFile": "module default", "FromModuleEnvironmentFile": "module default" } }""");
        File.WriteAllText(
            Path.Combine(_directory, "appsettings.Testing.json"),
            """{ "EvidentiaConfigTest": { "FromEnvironmentFile": "appsettings.Testing", "FromModuleEnvironmentFile": "appsettings.Testing" } }""");
        File.WriteAllText(
            Path.Combine(_directory, "modules.sample.Testing.json"),
            """{ "EvidentiaConfigTest": { "FromModuleEnvironmentFile": "modules.sample.Testing" } }""");

        // Same sources, in the same order, as WebApplication.CreateBuilder
        IConfigurationBuilder builder = new ConfigurationBuilder()
            .SetBasePath(_directory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Testing.json", optional: true);

        // Act
        builder.AddModuleConfiguration(["sample"], "Testing", []);
        IConfiguration configuration = builder.Build();

        // Assert
        configuration["EvidentiaConfigTest:FromEnvironmentFile"].ShouldBe("appsettings.Testing");
        configuration["EvidentiaConfigTest:FromModuleEnvironmentFile"].ShouldBe("modules.sample.Testing");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void EnsureRequiredSettings_Should_ListEveryMissingKey_OutsideDevelopment(string environmentName)
    {
        // Arrange
        IConfiguration configuration = Build(new Dictionary<string, string?> { ["ConnectionStrings:Database"] = "Host=db" });

        // Act
        InvalidOperationException exception = Should.Throw<InvalidOperationException>(
            () => configuration.EnsureRequiredSettings(HostEnvironment(environmentName)));

        // Assert
        exception.Message.ShouldContain("ConnectionStrings:Cache");
        exception.Message.ShouldContain("Cors:AllowedOrigins:0");
        exception.Message.ShouldContain("Identity:Google:ClientId");
        exception.Message.ShouldNotContain("ConnectionStrings:Database");
    }

    [Fact]
    public void EnsureRequiredSettings_Should_Pass_WhenEverythingIsSet()
    {
        // Arrange
        IConfiguration configuration = Build(Evidentia.Api.Extensions.ConfigurationExtensions.RequiredOutsideDevelopment
            .ToDictionary(key => key, _ => (string?)"value"));

        // Act & Assert
        Should.NotThrow(() => configuration.EnsureRequiredSettings(HostEnvironment(Environments.Production)));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("Codegen")]
    public void EnsureRequiredSettings_Should_NotRequireAnything_InOtherEnvironments(string environmentName)
    {
        // Arrange
        IConfiguration configuration = Build([]);

        // Act & Assert
        Should.NotThrow(() => configuration.EnsureRequiredSettings(HostEnvironment(environmentName)));
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    private static IConfiguration Build(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static HostingEnvironment HostEnvironment(string name) => new() { EnvironmentName = name };
}

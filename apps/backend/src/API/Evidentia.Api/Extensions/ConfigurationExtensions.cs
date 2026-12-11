using Microsoft.Extensions.Configuration.Json;

namespace Evidentia.Api.Extensions;

internal static class ConfigurationExtensions
{
    // Settings that Staging and Production must receive from outside (environment variables):
    // their appsettings files leave them empty on purpose, because they are secrets or depend on
    // where the API is deployed.
    internal static readonly string[] RequiredOutsideDevelopment =
    [
        "ConnectionStrings:Database",
        "ConnectionStrings:Cache",
        "Cors:AllowedOrigins:0",
        "Identity:Google:ClientId",
    ];

    // Adds the module files where an appsettings.{Environment}.json value can override them, and
    // restores the usual precedence of what CreateBuilder loaded after that file. Result, the last
    // one wins:
    //   appsettings.json < modules.{module}.json < appsettings.{Environment}.json
    //   < modules.{module}.{Environment}.json < user secrets (Development) < environment variables
    //   < command line
    // modules.{module}.json only holds module defaults; anything per environment (a Google client
    // id in Development, for instance) goes in appsettings.{Environment}.json or in the module's
    // environment file.
    internal static void AddModuleConfiguration(
        this IConfigurationBuilder configurationBuilder,
        string[] modules,
        string environmentName,
        string[] args)
    {
        int insertAt = IndexOfJsonFile(configurationBuilder.Sources, $"appsettings.{environmentName}.json");

        if (insertAt < 0)
        {
            insertAt = configurationBuilder.Sources.Count;
        }

        foreach (string module in modules)
        {
            var moduleDefaults = new JsonConfigurationSource
            {
                Path = $"modules.{module}.json",
                Optional = false,
                ReloadOnChange = true,
                FileProvider = configurationBuilder.GetFileProvider(),
            };

            configurationBuilder.Sources.Insert(insertAt++, moduleDefaults);
        }

        foreach (string module in modules)
        {
            configurationBuilder.AddJsonFile($"modules.{module}.{environmentName}.json", optional: true, reloadOnChange: true);
        }

        if (string.Equals(environmentName, Environments.Development, StringComparison.OrdinalIgnoreCase))
        {
            configurationBuilder.AddUserSecrets(typeof(ConfigurationExtensions).Assembly, optional: true, reloadOnChange: true);
        }

        configurationBuilder.AddEnvironmentVariables();
        configurationBuilder.AddCommandLine(args);
    }

    // Fails at startup, listing every missing key, instead of later with an unrelated error - or,
    // for Redis, silently falling back to in-memory sessions and cache.
    internal static void EnsureRequiredSettings(this IConfiguration configuration, IHostEnvironment environment)
    {
        if (!environment.IsProduction() && !environment.IsStaging())
        {
            return;
        }

        string[] missing = RequiredOutsideDevelopment
            .Where(key => string.IsNullOrWhiteSpace(configuration[key]))
            .ToArray();

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"Missing required settings for the {environment.EnvironmentName} environment: " +
                $"{string.Join(", ", missing)}. Set them as environment variables (':' becomes '__').");
        }
    }

    private static int IndexOfJsonFile(IList<IConfigurationSource> sources, string path)
    {
        for (int i = 0; i < sources.Count; i++)
        {
            if (sources[i] is JsonConfigurationSource json && string.Equals(json.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}

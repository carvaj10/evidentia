using Evidentia.Common.Infrastructure.Database;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Evidentia.Modules.Identity.Application.Abstractions.Data;
using Evidentia.Modules.Identity.Domain.Users;
using Evidentia.Modules.Identity.Infrastructure.Authentication;
using Evidentia.Modules.Identity.Infrastructure.Database;
using Evidentia.Modules.Identity.Infrastructure.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Evidentia.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);

        services.AddPersistence(configuration);

        services.AddOptions<IdentityModuleOptions>()
            .Bind(configuration.GetSection(IdentityModuleOptions.SectionName))
            .Validate<IHostEnvironment>(
                (options, environment) => !(options.DevSignIn.Enabled && environment.IsProduction()),
                "Identity:DevSignIn:Enabled must be false in Production: it lets anyone sign in as any email.")
            .ValidateOnStart();

        services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
        services.AddSingleton<ITeamMembership, TeamMembership>();
        services.AddSingleton<IClaimsTransformation, TeamRoleClaimsTransformation>();

        return services;
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = configuration.GetConnectionString("Database")!;

        services.AddModuleDbContext<IdentityDbContext>(connectionString, Schemas.Identity, npgsql =>
            npgsql.MapEnum<UserRole>("user_role", Schemas.Identity));

        services.AddScoped<IIdentityUnitOfWork>(sp => sp.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IUserRepository, UserRepository>();
    }
}

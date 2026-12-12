using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Evidentia.Common.Application;

public static class ApplicationConfiguration
{
    // Registers every module's FluentValidation validators. Handlers are not registered here:
    // Wolverine discovers them by convention in the same assemblies (see Program.cs).
    public static IServiceCollection AddApplication(this IServiceCollection services, Assembly[] moduleAssemblies)
    {
        services.AddValidatorsFromAssemblies(moduleAssemblies, includeInternalTypes: true);

        return services;
    }
}

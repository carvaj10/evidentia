using Evidentia.Modules.Identity.Infrastructure.Authentication;
using Microsoft.Extensions.Options;

namespace Evidentia.Modules.Identity.UnitTests.Authentication;

internal static class OptionsMonitorStub
{
    public static IOptionsMonitor<IdentityModuleOptions> Of(IdentityModuleOptions options)
    {
        IOptionsMonitor<IdentityModuleOptions> monitor = Substitute.For<IOptionsMonitor<IdentityModuleOptions>>();
        monitor.CurrentValue.Returns(options);

        return monitor;
    }
}

using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Microsoft.Extensions.Options;

namespace Evidentia.Modules.Identity.Infrastructure.Authentication;

// Read on every call (IOptionsMonitor): a change in modules.identity.json applies without
// restarting; one in environment variables needs a restart.
internal sealed class TeamMembership(IOptionsMonitor<IdentityModuleOptions> options) : ITeamMembership
{
    private static readonly char[] Separators = [',', ';', ' '];

    public bool IsTeamMember(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        string normalized = EmailAddress.Normalize(email);

        return options.CurrentValue.TeamEmails
            .SelectMany(entry => entry.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            .Any(teamEmail => EmailAddress.Normalize(teamEmail) == normalized);
    }
}

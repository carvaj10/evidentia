using System.Security.Claims;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Infrastructure.Authentication;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Microsoft.AspNetCore.Authentication;

namespace Evidentia.Modules.Identity.Infrastructure.Authentication;

// Adds the role claim ("team" or "client") on every authenticated request. It is not stored in
// the session cookie, so adding or removing a team email applies to sessions already open.
internal sealed class TeamRoleClaimsTransformation(ITeamMembership teamMembership) : IClaimsTransformation
{
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(c => c.Type == ClaimTypes.Role))
        {
            return Task.FromResult(principal);
        }

        string role = teamMembership.IsTeamMember(principal.GetEmail()) ? Roles.Team : Roles.Client;

        // New identities, not principal.Clone(): that one shares the identity objects, and adding
        // the claim to the cookie's own identity would persist the role when the cookie renews.
        var identities = principal.Identities.Select(identity => identity.Clone()).ToList();
        identities[0].AddClaim(new Claim(ClaimTypes.Role, role));

        return Task.FromResult(new ClaimsPrincipal(identities));
    }
}

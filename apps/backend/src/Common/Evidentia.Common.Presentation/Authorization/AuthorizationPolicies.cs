namespace Evidentia.Common.Presentation.Authorization;

// Named policies for .RequireAuthorization(...). Every endpoint already requires a signed-in user
// (fallback policy, see Evidentia.Api/Extensions/AuthenticationExtensions.cs); these narrow it.
public static class AuthorizationPolicies
{
    // Evidentia team only (role "team"): statistics and other internal views.
    public const string Team = "team";
}

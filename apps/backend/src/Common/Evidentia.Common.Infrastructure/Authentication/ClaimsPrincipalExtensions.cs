using System.Security.Claims;

namespace Evidentia.Common.Infrastructure.Authentication;

// Reads the session claims written at sign-in (SessionPrincipal in Common.Presentation).
public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal? principal)
    {
        string? value = principal?.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(value, out Guid userId) ? userId : null;
    }

    public static string? GetEmail(this ClaimsPrincipal? principal) =>
        principal?.FindFirstValue(ClaimTypes.Email);
}

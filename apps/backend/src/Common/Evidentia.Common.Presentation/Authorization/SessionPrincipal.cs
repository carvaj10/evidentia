using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Evidentia.Common.Presentation.Authorization;

// The identity stored in the session cookie. Only stable data: the role is added per request
// (claims transformation in the Identity module), never persisted in the cookie.
public static class SessionPrincipal
{
    public static ClaimsPrincipal Create(Guid userId, string email, string name)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString("D")),
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Name, name),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);

        return new ClaimsPrincipal(identity);
    }
}

using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Authorization;
using Evidentia.Common.Presentation.Endpoints.Results;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Evidentia.Api.Extensions;

// Session = httpOnly cookie issued by POST /api/auth/google (Identity module) after validating
// the Google ID token. The browser sends it by itself (fetch with credentials: "include"), also
// to the SignalR hub; JavaScript can't read it, so an XSS can't steal it.
//
// Private by default: the fallback policy requires a signed-in user on every endpoint that
// doesn't say otherwise; public endpoints opt out with .AllowAnonymous().
internal static class AuthenticationExtensions
{
    public const string SessionCookieName = "evidentia_session";

    internal static IServiceCollection AddSessionAuthentication(this IServiceCollection services, IHostEnvironment environment)
    {
        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = SessionCookieName;
                options.Cookie.HttpOnly = true;

                // Lax: sent when the frontend and the API share the site (localhost:3000 ->
                // localhost:8000, app.example.com -> api.example.com). On different sites it
                // would need SameSite=None + HTTPS.
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = environment.IsProduction()
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;

                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;

                // An API answers 401/403 with Problem Details, never with a redirect to a login page.
                options.Events.OnRedirectToLogin = context =>
                    WriteProblemAsync(context.HttpContext, SecurityErrors.Unauthenticated);
                options.Events.OnRedirectToAccessDenied = context =>
                    WriteProblemAsync(context.HttpContext, SecurityErrors.Forbidden);
            });

        services
            .AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthorizationPolicies.Team, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Team));

        return services;
    }

    private static Task WriteProblemAsync(HttpContext httpContext, Error error) =>
        ApiResults.Problem(Result.Failure(error)).ExecuteAsync(httpContext);
}

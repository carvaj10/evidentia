using Evidentia.Common.Presentation.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Identity.Presentation.Auth;

internal sealed class SignOut : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        // Anonymous on purpose: signing out with an expired session must not answer 401.
        app.MapPost("auth/logout", async (HttpContext httpContext) =>
        {
            await httpContext.SignOutAsync();

            return Results.NoContent();
        })
        .AllowAnonymous()
        .WithName("SignOut")
        .WithSummary("Sign out")
        .WithDescription("Ends the session (deletes the session cookie).")
        .Produces(StatusCodes.Status204NoContent)
        .WithTags(Tags.Identity);
    }
}

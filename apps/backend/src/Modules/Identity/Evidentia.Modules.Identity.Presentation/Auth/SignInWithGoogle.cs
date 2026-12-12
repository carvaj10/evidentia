using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Authorization;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Identity.Presentation.Auth;

// The frontend sends the "credential" (Google ID token) returned by the Sign in with Google
// button; on success the API sets the httpOnly session cookie. The ID token itself is never kept.
internal sealed class SignInWithGoogle : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/google", async (
                SignInWithGoogleRequest request,
                ISender sender,
                HttpContext httpContext,
                CancellationToken cancellationToken) =>
        {
            Result<SignedInUserResponse> result = await sender.Send(
                new SignInWithGoogleCommand(request.Credential ?? string.Empty),
                cancellationToken);

            if (result.IsFailure)
            {
                return ApiResults.Problem(result);
            }

            SignedInUserResponse user = result.Value;

            await httpContext.SignInAsync(SessionPrincipal.Create(user.Id, user.Email, user.Name));

            return Results.Ok(user);
        })
        .AllowAnonymous()
        .WithName("SignInWithGoogle")
        .WithSummary("Sign in with Google")
        .WithDescription(
            "Validates the Google ID token returned by the Sign in with Google button, creates the user on " +
            "the first sign-in and starts the session (httpOnly cookie).")
        .Produces<SignedInUserResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Identity);
    }

    internal sealed record SignInWithGoogleRequest(string? Credential);
}

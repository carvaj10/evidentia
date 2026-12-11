using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Identity.Application.Users.GetCurrentUser;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Identity.Presentation.Auth;

internal sealed class GetCurrentUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("auth/me", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CurrentUserResponse> result = await sender.Send(new GetCurrentUserQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCurrentUser")
        .WithSummary("Current user")
        .WithDescription("Returns the signed-in user and their role (team or client), or 401 without a session.")
        .Produces<CurrentUserResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Identity);
    }
}

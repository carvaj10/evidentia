using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Authorization;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Identity.Application.Users.GetUserStatistics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Identity.Presentation.Statistics;

internal sealed class GetUserStatistics : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("statistics/users", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<UserStatisticsResponse> result = await sender.Send(new GetUserStatisticsQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(AuthorizationPolicies.Team)
        .WithName("GetUserStatistics")
        .WithSummary("User statistics")
        .WithDescription("Evidentia team only: users by role, new users (30 days) and active users (7 days).")
        .Produces<UserStatisticsResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .WithStandardProblemResponses()
        .WithTags(Tags.Statistics);
    }
}

using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Authorization;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.GetCaseStatistics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Statistics;

internal sealed class GetCaseStatistics : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("statistics/cases", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CaseStatisticsResponse> result = await sender.Send(new GetCaseStatisticsQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(AuthorizationPolicies.Team)
        .WithName("GetCaseStatistics")
        .WithSummary("Case statistics")
        .WithDescription("Evidentia team only: case counts by status, recent cases, users with cases and invitations.")
        .Produces<CaseStatisticsResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .WithStandardProblemResponses()
        .WithTags(Tags.Statistics);
    }
}

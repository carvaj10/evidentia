using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Analyses.Application.Analyses.GetCaseAnalyses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Analyses.Presentation.Analyses;

internal sealed class GetCaseAnalyses : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases/{caseId:guid}/analyses", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CaseAnalysesResponse> result = await sender.Send(new GetCaseAnalysesQuery(caseId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCaseAnalyses")
        .WithSummary("Get case analyses")
        .WithDescription(
            "The latest analysis run with its progress, the analysis of each evidence and the case analyses " +
            "of the last run that completed them. Every statement carries the citations that back it.")
        .Produces<CaseAnalysesResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Analyses);
    }
}

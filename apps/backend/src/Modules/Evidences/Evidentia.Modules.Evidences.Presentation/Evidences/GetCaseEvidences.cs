using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Evidences.Application.Evidences.GetCaseEvidences;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Evidences.Presentation.Evidences;

internal sealed class GetCaseEvidences : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases/{caseId:guid}/evidences", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<EvidenceSummaryResponse>> result =
                await sender.Send(new GetCaseEvidencesQuery(caseId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCaseEvidences")
        .WithSummary("List case evidences")
        .WithDescription("Every evidence of the case, oldest first, without its text. failure_code says why a failed one could not be read.")
        .Produces<IReadOnlyList<EvidenceSummaryResponse>>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Evidences);
    }
}

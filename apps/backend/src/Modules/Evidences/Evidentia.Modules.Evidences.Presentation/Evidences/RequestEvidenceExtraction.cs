using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Evidences.Application.Evidences.RequestEvidenceExtraction;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Evidences.Presentation.Evidences;

internal sealed class RequestEvidenceExtraction : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases/{caseId:guid}/evidences/{evidenceId:guid}/extract", async (
            Guid caseId,
            Guid evidenceId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new RequestEvidenceExtractionCommand(caseId, evidenceId), cancellationToken);

            return result.Match(() => Results.Accepted(), ApiResults.Problem);
        })
        .WithName("RequestEvidenceExtraction")
        .WithSummary("Extract evidence text")
        .WithDescription(
            "Retries a failed extraction, or starts one that did not start on upload. " +
            "409 while it is processing or once processed.")
        .Produces(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Evidences);
    }
}

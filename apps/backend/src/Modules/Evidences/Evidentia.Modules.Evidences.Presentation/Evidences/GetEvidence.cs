using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Evidences.Application.Evidences.GetEvidence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Evidences.Presentation.Evidences;

internal sealed class GetEvidence : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases/{caseId:guid}/evidences/{evidenceId:guid}", async (
            Guid caseId,
            Guid evidenceId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<EvidenceResponse> result = await sender.Send(new GetEvidenceQuery(caseId, evidenceId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetEvidence")
        .WithSummary("Get evidence")
        .WithDescription("The evidence and, once processed, its text: whole (extracted_text) and per page (pages), which the analyses cite.")
        .Produces<EvidenceResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Evidences);
    }
}

using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Evidences.Application.Evidences.DeleteEvidence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Evidences.Presentation.Evidences;

internal sealed class DeleteEvidence : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("cases/{caseId:guid}/evidences/{evidenceId:guid}", async (
            Guid caseId,
            Guid evidenceId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new DeleteEvidenceCommand(caseId, evidenceId), cancellationToken);

            return result.Match(Results.NoContent, ApiResults.Problem);
        })
        .WithName("DeleteEvidence")
        .WithSummary("Delete evidence")
        .WithDescription(
            "Whoever uploaded it, or the case owner. Removes the file, its text and its analysis, and marks " +
            "the case analyses stale. 409 while its text is being extracted or the case is being analyzed.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .WithStandardProblemResponses()
        .WithTags(Tags.Evidences);
    }
}

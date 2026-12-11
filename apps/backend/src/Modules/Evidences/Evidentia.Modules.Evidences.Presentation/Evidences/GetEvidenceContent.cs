using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Evidences.Application.Evidences.GetEvidenceContent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Evidences.Presentation.Evidences;

internal sealed class GetEvidenceContent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases/{caseId:guid}/evidences/{evidenceId:guid}/content", async (
            Guid caseId,
            Guid evidenceId,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<EvidenceContentResponse> result =
                await sender.Send(new GetEvidenceContentQuery(caseId, evidenceId), cancellationToken);

            return result.Match(
                file =>
                {
                    // Uploaded content is served as data: the browser must not guess another type.
                    httpContext.Response.Headers.XContentTypeOptions = "nosniff";

                    return Results.File(file.Content, file.ContentType, file.FileName, enableRangeProcessing: true);
                },
                ApiResults.Problem);
        })
        .WithName("GetEvidenceContent")
        .WithSummary("Download evidence file")
        .WithDescription("The original file, as uploaded (attachment, with range support).")
        .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Evidences);
    }
}

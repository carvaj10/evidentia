using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Evidences.Presentation.Evidences;

internal sealed class UploadEvidence : IEndpoint
{
    // The file plus room for the multipart boundaries and headers. Kestrel's default (~30 MB) is
    // lower than Evidence.MaxFileSizeBytes, so it is raised for this endpoint only.
    private const long RequestSizeLimit = Evidence.MaxFileSizeBytes + 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases/{caseId:guid}/evidences", async (
            Guid caseId,
            IFormFile? file,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            // Without a file the validator answers Validation.Required for "file".
            await using Stream content = file?.OpenReadStream() ?? Stream.Null;

            Result<Guid> result = await sender.Send(
                new UploadEvidenceCommand(caseId, file?.FileName ?? string.Empty, file?.Length ?? 0, content),
                cancellationToken);

            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        // JSON API for an SPA: CSRF is covered by the X-Evidentia-Client header and SameSite.
        .DisableAntiforgery()
        .WithMetadata(new RequestSizeLimitAttribute(RequestSizeLimit))
        .Accepts<IFormFile>("multipart/form-data")
        .WithName("UploadEvidence")
        .WithSummary("Upload evidence")
        .WithDescription(
            "Multipart field \"file\": PDF, JPG, PNG, WEBP, DOCX, or a WhatsApp chat export (TXT or ZIP), " +
            "up to 50 MB. The text extraction runs in the background: follow it with the evidence.* events.")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Evidences);
    }
}

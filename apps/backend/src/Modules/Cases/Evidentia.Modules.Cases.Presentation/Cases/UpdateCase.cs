using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.UpdateCase;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class UpdateCase : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("cases/{caseId:guid}", async (
            Guid caseId,
            UpdateCaseRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateCaseCommand(caseId, request.Title ?? string.Empty, request.Description),
                cancellationToken);

            return result.Match(Results.NoContent, ApiResults.Problem);
        })
        .WithName("UpdateCase")
        .WithSummary("Edit case")
        .WithDescription(
            "Owner only. Replaces the title and the description (null or blank removes it). " +
            "A new description marks the case analyses stale.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }

    internal sealed record UpdateCaseRequest(string? Title, string? Description);
}

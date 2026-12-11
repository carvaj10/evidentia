using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.InviteCaseMember;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class InviteCaseMember : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases/{caseId:guid}/members", async (
            Guid caseId,
            InviteCaseMemberRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new InviteCaseMemberCommand(caseId, request.Email ?? string.Empty),
                cancellationToken);

            return result.Match(Results.NoContent, ApiResults.Problem);
        })
        .WithName("InviteCaseMember")
        .WithSummary("Invite to case")
        .WithDescription(
            "Owner only. Gives the person with that Google email access to the case; they see it when they sign in.")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }

    internal sealed record InviteCaseMemberRequest(string? Email);
}

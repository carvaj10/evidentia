using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.CreateCase;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class CreateCase : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases", async (CreateCaseRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateCaseCommand(request.Title ?? string.Empty, request.Description),
                cancellationToken);

            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .WithName("CreateCase")
        .WithSummary("Create case")
        .WithDescription("Creates a dispute case in draft status, owned by the signed-in user, and returns its id.")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }

    internal sealed record CreateCaseRequest(string? Title, string? Description);
}

using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.GetCase;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class GetCase : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases/{caseId:guid}", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CaseResponse> result = await sender.Send(new GetCaseQuery(caseId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCase")
        .WithSummary("Get case")
        .WithDescription("Returns the case if the signed-in user owns it or was invited to it; 404 otherwise.")
        .Produces<CaseResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }
}

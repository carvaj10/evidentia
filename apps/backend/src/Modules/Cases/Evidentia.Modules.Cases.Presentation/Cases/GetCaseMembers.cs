using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.GetCaseMembers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class GetCaseMembers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases/{caseId:guid}/members", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CaseMembersResponse> result = await sender.Send(new GetCaseMembersQuery(caseId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCaseMembers")
        .WithSummary("Case members")
        .WithDescription("Owner and invited people of the case, and whether the signed-in user can invite.")
        .Produces<CaseMembersResponse>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }
}

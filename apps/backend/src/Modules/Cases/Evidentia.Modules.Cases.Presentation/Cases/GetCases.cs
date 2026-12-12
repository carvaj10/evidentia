using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Paging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Cases.Application.Cases.GetCases;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Cases.Presentation.Cases;

internal sealed class GetCases : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cases", async (
            ISender sender,
            CancellationToken cancellationToken,
            int page = 1,
            [FromQuery(Name = "page_size")] int pageSize = 20) =>
        {
            Result<PagedList<CaseSummaryResponse>> result =
                await sender.Send(new GetCasesQuery(page, pageSize), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetCases")
        .WithSummary("List my cases")
        .WithDescription("Paged list, newest first, of the cases the signed-in user owns or was invited to.")
        .Produces<PagedList<CaseSummaryResponse>>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Cases);
    }
}

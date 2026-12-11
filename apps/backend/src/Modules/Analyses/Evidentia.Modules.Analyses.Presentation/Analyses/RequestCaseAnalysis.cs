using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints;
using Evidentia.Common.Presentation.Endpoints.Results;
using Evidentia.Modules.Analyses.Application.AnalysisRuns.RequestCaseAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Evidentia.Modules.Analyses.Presentation.Analyses;

internal sealed class RequestCaseAnalysis : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cases/{caseId:guid}/analyze", async (Guid caseId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new RequestCaseAnalysisCommand(caseId), cancellationToken);

            return result.Match(id => Results.Accepted(value: new AnalysisRunAccepted(id)), ApiResults.Problem);
        })
        .WithName("RequestCaseAnalysis")
        .WithSummary("Analyze the case")
        .WithDescription(
            "Starts an analysis run in the background: first each processed evidence without an analysis, " +
            "then the whole case. Progress arrives on /hubs/cases (agent.progress, evidence.analyzed, " +
            "analysis.completed or analysis.failed). 409 while another run of the case is going on; " +
            "400 if no evidence is processed yet.")
        .Produces<AnalysisRunAccepted>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .WithStandardProblemResponses()
        .WithTags(Tags.Analyses);
    }

    internal sealed record AnalysisRunAccepted(Guid Id);
}

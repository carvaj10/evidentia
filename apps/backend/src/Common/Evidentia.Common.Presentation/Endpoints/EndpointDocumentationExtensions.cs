using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Evidentia.Common.Presentation.Endpoints;

public static class EndpointDocumentationExtensions
{
    public static RouteHandlerBuilder WithStandardProblemResponses(this RouteHandlerBuilder builder)
    {
        return builder
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }
}

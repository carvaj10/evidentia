using Evidentia.Common.Infrastructure.Logging;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Evidentia.Api.Middleware;

// Last resort for exceptions that escape Sender (which already wraps handler exceptions in
// EvidentiaException). Never leaks the exception to the client: a generic 500 Problem Details.
internal sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        string body = await RequestBodyReader.ReadRedactedAsync(httpContext.Request);

        logger.LogError(
            exception,
            "Unhandled exception: {Message} RequestMethod = {RequestMethod} RequestPath = {RequestPath} RequestBody = {RequestBody}",
            exception.Message,
            httpContext.Request.Method,
            $"{httpContext.Request.Path}{httpContext.Request.QueryString}",
            body);

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Type = "https://tools.ietf.org/html/rfc7231#section-6.6.1",
            Title = "Server failure"
        };

        httpContext.Response.StatusCode = problemDetails.Status.Value;

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}

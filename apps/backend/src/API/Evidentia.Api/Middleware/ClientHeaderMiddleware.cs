using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints.Results;

namespace Evidentia.Api.Middleware;

// CSRF guard for the cookie session. Every request that changes something (POST, PUT, PATCH,
// DELETE) to /api or /hubs must carry the X-Evidentia-Client header. A form or a script on
// another site can't send a custom header without a CORS preflight, and the preflight only
// succeeds for the origins in Cors:AllowedOrigins.
internal sealed class ClientHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Evidentia-Client";

    public Task InvokeAsync(HttpContext context)
    {
        if (RequiresHeader(context.Request) && !context.Request.Headers.ContainsKey(HeaderName))
        {
            return ApiResults
                .Problem(Result.Failure(SecurityErrors.ClientHeaderRequired(HeaderName)))
                .ExecuteAsync(context);
        }

        return next(context);
    }

    private static bool RequiresHeader(HttpRequest request) =>
        !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
        && (request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase));
}

using Microsoft.AspNetCore.Routing;

namespace Evidentia.Common.Presentation.Endpoints;

// One class per endpoint. Discovered by reflection (AddEndpoints) and mapped under /api
// (MapEndpoints in Program.cs) - never registered by hand.
public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}

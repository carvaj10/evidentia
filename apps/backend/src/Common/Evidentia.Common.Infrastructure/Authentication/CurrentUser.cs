using System.Security.Claims;
using Evidentia.Common.Application.Authentication;
using Microsoft.AspNetCore.Http;

namespace Evidentia.Common.Infrastructure.Authentication;

internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true && Principal.GetUserId() is not null;

    public Guid UserId => Principal.GetUserId()
        ?? throw new InvalidOperationException("There is no signed-in user in the current context.");

    public string Email => Principal.GetEmail()
        ?? throw new InvalidOperationException("There is no signed-in user in the current context.");

    public bool IsTeamMember => Principal?.IsInRole(Roles.Team) == true;
}

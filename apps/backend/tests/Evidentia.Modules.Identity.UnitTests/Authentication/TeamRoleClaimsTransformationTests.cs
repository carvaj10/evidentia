using System.Security.Claims;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Presentation.Authorization;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Evidentia.Modules.Identity.Infrastructure.Authentication;

namespace Evidentia.Modules.Identity.UnitTests.Authentication;

public sealed class TeamRoleClaimsTransformationTests
{
    private readonly ITeamMembership _teamMembership = Substitute.For<ITeamMembership>();

    [Theory]
    [InlineData(true, Roles.Team)]
    [InlineData(false, Roles.Client)]
    public async Task TransformAsync_Should_AddTheRoleFromTheTeamList(bool isTeamMember, string expectedRole)
    {
        // Arrange
        _teamMembership.IsTeamMember("ana@example.com").Returns(isTeamMember);
        ClaimsPrincipal session = SessionPrincipal.Create(Guid.NewGuid(), "ana@example.com", "Ana");
        var transformation = new TeamRoleClaimsTransformation(_teamMembership);

        // Act
        ClaimsPrincipal transformed = await transformation.TransformAsync(session);

        // Assert
        transformed.IsInRole(expectedRole).ShouldBeTrue();
        session.HasClaim(c => c.Type == ClaimTypes.Role).ShouldBeFalse();
    }

    [Fact]
    public async Task TransformAsync_Should_LeaveAnonymousUsersAlone()
    {
        // Arrange
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        var transformation = new TeamRoleClaimsTransformation(_teamMembership);

        // Act
        ClaimsPrincipal transformed = await transformation.TransformAsync(anonymous);

        // Assert
        transformed.ShouldBeSameAs(anonymous);
        _teamMembership.DidNotReceiveWithAnyArgs().IsTeamMember(default);
    }
}

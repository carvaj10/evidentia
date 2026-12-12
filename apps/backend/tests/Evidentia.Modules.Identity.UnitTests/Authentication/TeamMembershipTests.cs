using Evidentia.Modules.Identity.Infrastructure.Authentication;

namespace Evidentia.Modules.Identity.UnitTests.Authentication;

public sealed class TeamMembershipTests
{
    private readonly TeamMembership _membership = new(OptionsMonitorStub.Of(new IdentityModuleOptions
    {
        TeamEmails = ["lead@evidentia.test", "ana@evidentia.test, Luis@Evidentia.test"],
    }));

    [Theory]
    [InlineData("lead@evidentia.test")]
    [InlineData("LEAD@evidentia.test")]
    [InlineData(" ana@evidentia.test ")]
    [InlineData("luis@evidentia.test")]
    public void IsTeamMember_Should_MatchListedEmails_CaseInsensitively(string email)
    {
        _membership.IsTeamMember(email).ShouldBeTrue();
    }

    [Theory]
    [InlineData("someone@gmail.com")]
    [InlineData("")]
    [InlineData(null)]
    public void IsTeamMember_Should_RejectEveryoneElse(string? email)
    {
        _membership.IsTeamMember(email).ShouldBeFalse();
    }
}

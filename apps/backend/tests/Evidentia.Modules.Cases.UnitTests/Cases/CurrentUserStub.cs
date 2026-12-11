using Evidentia.Common.Application.Authentication;

namespace Evidentia.Modules.Cases.UnitTests.Cases;

internal static class CurrentUserStub
{
    public static ICurrentUser Of(Guid userId, string email)
    {
        ICurrentUser currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.UserId.Returns(userId);
        currentUser.Email.Returns(email);

        return currentUser;
    }
}

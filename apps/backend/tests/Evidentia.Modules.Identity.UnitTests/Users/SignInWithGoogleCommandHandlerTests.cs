using Evidentia.Common.Application.Clock;
using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Evidentia.Modules.Identity.Application.Abstractions.Data;
using Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;
using Evidentia.Modules.Identity.Domain.Users;

namespace Evidentia.Modules.Identity.UnitTests.Users;

public sealed class SignInWithGoogleCommandHandlerTests
{
    private static readonly DateTime UtcNow = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    private readonly IGoogleTokenValidator _validator = Substitute.For<IGoogleTokenValidator>();
    private readonly ITeamMembership _teamMembership = Substitute.For<ITeamMembership>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly SignInWithGoogleCommandHandler _handler;

    public SignInWithGoogleCommandHandlerTests()
    {
        IDateTimeProvider clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(UtcNow);

        _handler = new SignInWithGoogleCommandHandler(_validator, _teamMembership, _users, _unitOfWork, clock);
    }

    [Fact]
    public async Task Handle_Should_CreateTheUser_OnTheFirstSignIn()
    {
        // Arrange
        GivenGoogleSays(new GoogleIdentity("sub-1", "Ana@Example.com", EmailVerified: true, "Ana", null));
        User? inserted = null;
        _users.Insert(Arg.Do<User>(u => inserted = u));

        // Act
        Result<SignedInUserResponse> result = await _handler.Handle(new SignInWithGoogleCommand("token"), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        inserted.ShouldNotBeNull();
        inserted.GoogleSubject.ShouldBe("sub-1");
        inserted.Email.ShouldBe("ana@example.com");
        inserted.Role.ShouldBe(UserRole.Client);
        inserted.LastSignInAt.ShouldBe(UtcNow);
        result.Value.Id.ShouldBe(inserted.Id);
        result.Value.Role.ShouldBe("client");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_RefreshTheExistingUser_WithoutInsertingAnother()
    {
        // Arrange
        var existing = User.Create("sub-1", "old@example.com", "Old name", null, UserRole.Client, UtcNow.AddDays(-3));
        _users.GetByGoogleSubjectAsync("sub-1", Arg.Any<CancellationToken>()).Returns(existing);
        _teamMembership.IsTeamMember("new@example.com").Returns(true);
        GivenGoogleSays(new GoogleIdentity("sub-1", "new@example.com", EmailVerified: true, "New name", null));

        // Act
        Result<SignedInUserResponse> result = await _handler.Handle(new SignInWithGoogleCommand("token"), CancellationToken.None);

        // Assert
        result.Value.Id.ShouldBe(existing.Id);
        result.Value.Role.ShouldBe("team");
        existing.Email.ShouldBe("new@example.com");
        existing.Name.ShouldBe("New name");
        existing.Role.ShouldBe(UserRole.Team);
        existing.LastSignInAt.ShouldBe(UtcNow);
        _users.DidNotReceive().Insert(Arg.Any<User>());
    }

    [Fact]
    public async Task Handle_Should_Fail_WhenTheEmailIsNotVerified()
    {
        // Arrange
        GivenGoogleSays(new GoogleIdentity("sub-1", "ana@example.com", EmailVerified: false, "Ana", null));

        // Act
        Result<SignedInUserResponse> result = await _handler.Handle(new SignInWithGoogleCommand("token"), CancellationToken.None);

        // Assert
        result.Error.ShouldBe(UserErrors.EmailNotVerified);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Should_ReturnTheValidatorError_WhenTheTokenIsInvalid()
    {
        // Arrange
        _validator.ValidateAsync("bad", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken));

        // Act
        Result<SignedInUserResponse> result = await _handler.Handle(new SignInWithGoogleCommand("bad"), CancellationToken.None);

        // Assert
        result.Error.ShouldBe(UserErrors.InvalidGoogleToken);
        await _users.DidNotReceive().GetByGoogleSubjectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private void GivenGoogleSays(GoogleIdentity identity) =>
        _validator.ValidateAsync("token", Arg.Any<CancellationToken>()).Returns(Result.Success(identity));
}

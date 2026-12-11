using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Application.Abstractions.Authentication;
using Evidentia.Modules.Identity.Domain.Users;
using Evidentia.Modules.Identity.Infrastructure.Authentication;
using Microsoft.Extensions.Logging.Abstractions;

namespace Evidentia.Modules.Identity.UnitTests.Authentication;

// Only what can be checked offline: real Google tokens are covered by Google's library.
public sealed class GoogleTokenValidatorTests
{
    [Fact]
    public async Task ValidateAsync_Should_AcceptDevCredentials_WhenDevSignInIsEnabled()
    {
        // Arrange
        GoogleTokenValidator validator = Create(clientId: string.Empty, devSignIn: true);

        // Act
        Result<GoogleIdentity> result = await validator.ValidateAsync("dev:Ana@Example.com");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Email.ShouldBe("ana@example.com");
        result.Value.Subject.ShouldBe("dev|ana@example.com");
        result.Value.EmailVerified.ShouldBeTrue();
    }

    [Fact]
    public async Task ValidateAsync_Should_TreatDevCredentialsAsGoogleTokens_WhenDevSignInIsDisabled()
    {
        // Arrange
        GoogleTokenValidator validator = Create(clientId: "client.apps.googleusercontent.com", devSignIn: false);

        // Act
        Result<GoogleIdentity> result = await validator.ValidateAsync("dev:ana@example.com");

        // Assert
        result.Error.ShouldBe(UserErrors.InvalidGoogleToken);
    }

    [Fact]
    public async Task ValidateAsync_Should_Fail_WhenGoogleIsNotConfigured()
    {
        // Arrange
        GoogleTokenValidator validator = Create(clientId: string.Empty, devSignIn: false);

        // Act
        Result<GoogleIdentity> result = await validator.ValidateAsync("eyJhbGciOi...");

        // Assert
        result.Error.ShouldBe(UserErrors.GoogleSignInNotConfigured);
    }

    [Theory]
    [InlineData("not-a-jwt")]
    [InlineData("a.b.c")]
    public async Task ValidateAsync_Should_RejectMalformedTokens(string credential)
    {
        // Arrange
        GoogleTokenValidator validator = Create(clientId: "client.apps.googleusercontent.com", devSignIn: false);

        // Act
        Result<GoogleIdentity> result = await validator.ValidateAsync(credential);

        // Assert
        result.Error.ShouldBe(UserErrors.InvalidGoogleToken);
    }

    [Fact]
    public async Task ValidateAsync_Should_RejectDevCredentialsWithoutAnEmail()
    {
        // Arrange
        GoogleTokenValidator validator = Create(clientId: string.Empty, devSignIn: true);

        // Act
        Result<GoogleIdentity> result = await validator.ValidateAsync("dev:nobody");

        // Assert
        result.Error.ShouldBe(UserErrors.InvalidGoogleToken);
    }

    private static GoogleTokenValidator Create(string clientId, bool devSignIn) =>
        new(
            OptionsMonitorStub.Of(new IdentityModuleOptions
            {
                Google = new IdentityModuleOptions.GoogleOptions { ClientId = clientId },
                DevSignIn = new IdentityModuleOptions.DevSignInOptions { Enabled = devSignIn },
            }),
            NullLogger<GoogleTokenValidator>.Instance);
}

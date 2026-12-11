using Evidentia.Common.Domain;
using Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;
using FluentValidation.TestHelper;

namespace Evidentia.Modules.Identity.UnitTests.Users;

public sealed class SignInWithGoogleCommandValidatorTests
{
    private readonly SignInWithGoogleCommandValidator _validator = new();

    [Fact]
    public void Validate_Should_RequireTheCredential()
    {
        TestValidationResult<SignInWithGoogleCommand> result = _validator.TestValidate(new SignInWithGoogleCommand(string.Empty));

        result.ShouldHaveValidationErrorFor(c => c.Credential).WithErrorCode(ValidationCodes.Required);
    }

    [Fact]
    public void Validate_Should_RejectOversizedCredentials()
    {
        var command = new SignInWithGoogleCommand(new string('x', SignInWithGoogleCommandValidator.CredentialMaxLength + 1));

        TestValidationResult<SignInWithGoogleCommand> result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(c => c.Credential).WithErrorCode(ValidationCodes.MaxLength);
    }
}

using Evidentia.Common.Domain;
using FluentValidation;

namespace Evidentia.Modules.Identity.Application.Users.SignInWithGoogle;

internal sealed class SignInWithGoogleCommandValidator : AbstractValidator<SignInWithGoogleCommand>
{
    public const int CredentialMaxLength = 4096;

    public SignInWithGoogleCommandValidator()
    {
        RuleFor(c => c.Credential)
            .NotEmpty()
            .WithErrorCode(ValidationCodes.Required)
            .WithState(_ => new { field = "credential" })
            .MaximumLength(CredentialMaxLength)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = "credential", max = CredentialMaxLength });
    }
}

using Evidentia.Common.Domain;
using FluentValidation;

namespace Evidentia.Modules.Cases.Application.Cases.InviteCaseMember;

internal sealed class InviteCaseMemberCommandValidator : AbstractValidator<InviteCaseMemberCommand>
{
    public const int EmailMaxLength = 320;

    public InviteCaseMemberCommandValidator()
    {
        RuleFor(c => c.Email)
            .NotEmpty()
            .WithErrorCode(ValidationCodes.Required)
            .WithState(_ => new { field = "email" })
            .MaximumLength(EmailMaxLength)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = "email", max = EmailMaxLength })
            .EmailAddress()
            .WithErrorCode(ValidationCodes.InvalidEmail)
            .WithState(_ => new { field = "email" });
    }
}

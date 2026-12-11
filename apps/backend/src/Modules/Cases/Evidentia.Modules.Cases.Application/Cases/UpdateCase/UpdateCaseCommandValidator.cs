using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Domain.Cases;
using FluentValidation;

namespace Evidentia.Modules.Cases.Application.Cases.UpdateCase;

// Same rules as CreateCaseCommandValidator.
internal sealed class UpdateCaseCommandValidator : AbstractValidator<UpdateCaseCommand>
{
    public UpdateCaseCommandValidator()
    {
        RuleFor(c => c.Title)
            .NotEmpty()
            .WithErrorCode(ValidationCodes.Required)
            .WithState(_ => new { field = "title" })
            .MaximumLength(Case.TitleMaxLength)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = "title", max = Case.TitleMaxLength });

        RuleFor(c => c.Description)
            .MaximumLength(Case.DescriptionMaxLength)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = "description", max = Case.DescriptionMaxLength });
    }
}

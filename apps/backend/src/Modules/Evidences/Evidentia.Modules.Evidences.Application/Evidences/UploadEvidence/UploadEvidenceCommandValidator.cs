using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Domain.Evidences;
using FluentValidation;

namespace Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;

internal sealed class UploadEvidenceCommandValidator : AbstractValidator<UploadEvidenceCommand>
{
    // The multipart field the client sends.
    private const string Field = "file";

    public UploadEvidenceCommandValidator()
    {
        RuleFor(c => c.FileName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithErrorCode(ValidationCodes.Required)
            .WithState(_ => new { field = Field })
            .MaximumLength(Evidence.FileNameMaxLength)
            .WithErrorCode(ValidationCodes.MaxLength)
            .WithState(_ => new { field = Field, max = Evidence.FileNameMaxLength })
            .Must(fileName => EvidenceFileFormat.FromFileName(fileName) is not null)
            .WithErrorCode(ValidationCodes.UnsupportedFileType)
            .WithState(_ => new { field = Field });

        // Without a file the name is already reported as required: one error is enough.
        RuleFor(c => c.SizeBytes)
            .Cascade(CascadeMode.Stop)
            .GreaterThan(0)
            .WithErrorCode(ValidationCodes.Required)
            .WithState(_ => new { field = Field })
            .LessThanOrEqualTo(Evidence.MaxFileSizeBytes)
            .WithErrorCode(ValidationCodes.FileTooLarge)
            .WithState(_ => new { field = Field, maxBytes = Evidence.MaxFileSizeBytes })
            .When(c => !string.IsNullOrEmpty(c.FileName));
    }
}

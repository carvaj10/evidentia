using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;
using Evidentia.Modules.Evidences.Domain.Evidences;
using FluentValidation.TestHelper;

namespace Evidentia.Modules.Evidences.UnitTests.Evidences;

public sealed class UploadEvidenceCommandValidatorTests
{
    private readonly UploadEvidenceCommandValidator _validator = new();

    [Fact]
    public void Validate_Should_Pass_ForASupportedFileWithinTheLimit()
    {
        // Act
        TestValidationResult<UploadEvidenceCommand> result = _validator.TestValidate(Command("invoice.pdf", 1024));

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_Should_ReportOneRequiredError_WhenThereIsNoFile()
    {
        // Act
        TestValidationResult<UploadEvidenceCommand> result = _validator.TestValidate(Command(string.Empty, 0));

        // Assert
        result.Errors.ShouldHaveSingleItem().ErrorCode.ShouldBe(ValidationCodes.Required);
    }

    [Theory]
    [InlineData("setup.exe", 1024, ValidationCodes.UnsupportedFileType)]
    [InlineData("invoice.pdf", 0, ValidationCodes.Required)]
    [InlineData("invoice.pdf", Evidence.MaxFileSizeBytes + 1, ValidationCodes.FileTooLarge)]
    public void Validate_Should_RejectTheFile(string fileName, long sizeBytes, string expectedCode)
    {
        // Act
        TestValidationResult<UploadEvidenceCommand> result = _validator.TestValidate(Command(fileName, sizeBytes));

        // Assert
        result.Errors.ShouldHaveSingleItem().ErrorCode.ShouldBe(expectedCode);
    }

    [Fact]
    public void Validate_Should_RejectNamesOverTheLimit()
    {
        // Arrange
        string fileName = new string('x', Evidence.FileNameMaxLength) + ".pdf";

        // Act
        TestValidationResult<UploadEvidenceCommand> result = _validator.TestValidate(Command(fileName, 1024));

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.FileName).WithErrorCode(ValidationCodes.MaxLength);
    }

    private static UploadEvidenceCommand Command(string fileName, long sizeBytes) =>
        new(Guid.NewGuid(), fileName, sizeBytes, Stream.Null);
}

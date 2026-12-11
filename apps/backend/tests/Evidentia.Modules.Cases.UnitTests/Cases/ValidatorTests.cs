using Evidentia.Common.Domain;
using Evidentia.Modules.Cases.Application.Cases.CreateCase;
using Evidentia.Modules.Cases.Application.Cases.GetCases;
using Evidentia.Modules.Cases.Application.Cases.InviteCaseMember;
using Evidentia.Modules.Cases.Application.Cases.UpdateCase;
using Evidentia.Modules.Cases.Domain.Cases;
using FluentValidation.TestHelper;

namespace Evidentia.Modules.Cases.UnitTests.Cases;

public sealed class ValidatorTests
{
    [Fact]
    public void CreateCase_Should_RequireATitleWithinTheLimit()
    {
        var validator = new CreateCaseCommandValidator();

        validator.TestValidate(new CreateCaseCommand(string.Empty, null))
            .ShouldHaveValidationErrorFor(c => c.Title).WithErrorCode(ValidationCodes.Required);
        validator.TestValidate(new CreateCaseCommand(new string('x', Case.TitleMaxLength + 1), null))
            .ShouldHaveValidationErrorFor(c => c.Title).WithErrorCode(ValidationCodes.MaxLength);
        validator.TestValidate(new CreateCaseCommand("Valid", null)).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("", ValidationCodes.Required)]
    [InlineData("not-an-email", ValidationCodes.InvalidEmail)]
    public void InviteCaseMember_Should_RequireAValidEmail(string email, string expectedCode)
    {
        var validator = new InviteCaseMemberCommandValidator();

        validator.TestValidate(new InviteCaseMemberCommand(Guid.NewGuid(), email))
            .ShouldHaveValidationErrorFor(c => c.Email).WithErrorCode(expectedCode);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void GetCases_Should_RejectInvalidPaging(int page, int pageSize)
    {
        var validator = new GetCasesQueryValidator();

        validator.TestValidate(new GetCasesQuery(page, pageSize)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void UpdateCase_Should_ApplyTheSameRulesAsCreate()
    {
        var validator = new UpdateCaseCommandValidator();
        var caseId = Guid.NewGuid();

        validator.TestValidate(new UpdateCaseCommand(caseId, "  ", null))
            .ShouldHaveValidationErrorFor(c => c.Title).WithErrorCode(ValidationCodes.Required);
        validator.TestValidate(new UpdateCaseCommand(caseId, new string('x', Case.TitleMaxLength + 1), null))
            .ShouldHaveValidationErrorFor(c => c.Title).WithErrorCode(ValidationCodes.MaxLength);
        validator.TestValidate(new UpdateCaseCommand(caseId, "Valid", new string('x', Case.DescriptionMaxLength + 1)))
            .ShouldHaveValidationErrorFor(c => c.Description).WithErrorCode(ValidationCodes.MaxLength);
        validator.TestValidate(new UpdateCaseCommand(caseId, "Valid", null)).ShouldNotHaveAnyValidationErrors();
    }
}

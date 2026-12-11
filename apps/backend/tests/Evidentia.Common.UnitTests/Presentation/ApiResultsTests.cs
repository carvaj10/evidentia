using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Endpoints.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Evidentia.Common.UnitTests.Presentation;

public sealed class ApiResultsTests
{
    [Theory]
    [InlineData(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.Problem, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorType.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ErrorType.Unauthorized, StatusCodes.Status401Unauthorized)]
    [InlineData(ErrorType.Failure, StatusCodes.Status500InternalServerError)]
    public void Problem_Should_MapErrorTypeToStatusCode(ErrorType type, int expectedStatus)
    {
        // Arrange
        Result result = Result.Failure(new Error("Test.Code", type));

        // Act
        ProblemHttpResult problem = ApiResults.Problem(result).ShouldBeOfType<ProblemHttpResult>();

        // Assert
        problem.StatusCode.ShouldBe(expectedStatus);
    }

    [Fact]
    public void Problem_Should_AlwaysWrapErrorsInAnArray_WhenErrorIsSingle()
    {
        // Arrange
        Error error = Error.NotFound("Case.NotFound", new { caseId = Guid.NewGuid() });

        // Act
        ProblemHttpResult problem = ApiResults.Problem(Result.Failure(error)).ShouldBeOfType<ProblemHttpResult>();

        // Assert
        Error[] errors = problem.ProblemDetails.Extensions["errors"].ShouldBeOfType<Error[]>();
        errors.ShouldHaveSingleItem().ShouldBe(error);
        problem.ProblemDetails.Title.ShouldBe("Case.NotFound");
    }
}

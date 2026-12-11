using Evidentia.Common.Domain;

namespace Evidentia.Common.UnitTests.Domain;

public sealed class ResultTests
{
    [Fact]
    public void Value_Should_Throw_WhenResultIsFailure()
    {
        // Arrange
        Result<int> result = Result.Failure<int>(Error.Problem("Test.Failure"));

        // Act
        Action act = () => _ = result.Value;

        // Assert
        act.ShouldThrow<InvalidOperationException>();
    }

    [Fact]
    public void ImplicitConversion_Should_ReturnNullValueFailure_WhenValueIsNull()
    {
        // Arrange
        string? value = null;

        // Act
        Result<string> result = value;

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Error.NullValue);
    }

    [Fact]
    public void Constructor_Should_Throw_WhenSuccessCarriesAnError()
    {
        // Arrange
        Error error = Error.Problem("Test.Failure");

        // Act
        Action act = () => _ = new Result(true, error);

        // Assert
        act.ShouldThrow<ArgumentException>();
    }
}

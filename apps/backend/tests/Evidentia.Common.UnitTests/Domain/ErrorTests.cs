using Evidentia.Common.Domain;

namespace Evidentia.Common.UnitTests.Domain;

public sealed class ErrorTests
{
    [Fact]
    public void Equals_Should_BeTrue_WhenCodeTypeAndParametersMatch()
    {
        // Arrange
        var caseId = Guid.NewGuid();
        Error first = Error.NotFound("Case.NotFound", new { caseId });
        Error second = Error.NotFound("Case.NotFound", new { caseId });

        // Act
        bool areEqual = first.Equals(second);

        // Assert
        areEqual.ShouldBeTrue();
        first.GetHashCode().ShouldBe(second.GetHashCode());
    }

    [Fact]
    public void Equals_Should_BeFalse_WhenParametersDiffer()
    {
        // Arrange
        Error first = Error.NotFound("Case.NotFound", new { caseId = Guid.NewGuid() });
        Error second = Error.NotFound("Case.NotFound", new { caseId = Guid.NewGuid() });

        // Act
        bool areEqual = first.Equals(second);

        // Assert
        areEqual.ShouldBeFalse();
    }

    [Fact]
    public void Parameters_Should_ExposeAnonymousObjectProperties_WhenCreated()
    {
        // Arrange
        var caseId = Guid.NewGuid();

        // Act
        Error error = Error.Problem("Case.Closed", new { caseId, status = "closed" });

        // Assert
        error.Parameters["caseId"].ShouldBe(caseId);
        error.Parameters["status"].ShouldBe("closed");
    }
}

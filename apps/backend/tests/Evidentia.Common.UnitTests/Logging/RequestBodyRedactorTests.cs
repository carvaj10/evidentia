using Evidentia.Common.Infrastructure.Logging;

namespace Evidentia.Common.UnitTests.Logging;

public sealed class RequestBodyRedactorTests
{
    [Fact]
    public void Redact_Should_HideSensitiveValues_WhenBodyIsJson()
    {
        // Arrange
        const string body = """{"title":"Disputa","api_key":"abc","nested":{"password":"secret"}}""";

        // Act
        string redacted = RequestBodyRedactor.Redact(body);

        // Assert
        redacted.ShouldContain("Disputa");
        redacted.ShouldNotContain("abc");
        redacted.ShouldNotContain("secret");
    }

    [Fact]
    public void Redact_Should_ReturnEmpty_WhenBodyIsBlank()
    {
        // Act
        string redacted = RequestBodyRedactor.Redact("   ");

        // Assert
        redacted.ShouldBeEmpty();
    }
}

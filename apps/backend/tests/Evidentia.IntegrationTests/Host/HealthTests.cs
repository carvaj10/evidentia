using System.Net;
using System.Text.Json;
using Evidentia.IntegrationTests.Infrastructure;

namespace Evidentia.IntegrationTests.Host;

public sealed class HealthTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Health_Should_ReportHealthy_WhenPostgresAndRedisAreUp()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/health");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("status").GetString().ShouldBe("Healthy");
        body.RootElement.GetProperty("entries").GetProperty("postgres").GetProperty("status").GetString().ShouldBe("Healthy");
        body.RootElement.GetProperty("entries").GetProperty("redis").GetProperty("status").GetString().ShouldBe("Healthy");
    }

    [Fact]
    public async Task ErrorCatalog_Should_ServeBilingualEntriesInSnakeCase()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/error-catalog");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement required = body.RootElement.GetProperty("Validation.Required");
        required.GetProperty("type").GetString().ShouldBe("validation");
        required.GetProperty("es").GetString().ShouldNotBeNullOrWhiteSpace();
        required.GetProperty("en").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}

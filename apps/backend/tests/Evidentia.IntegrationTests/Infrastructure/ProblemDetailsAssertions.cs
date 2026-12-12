using System.Net;
using System.Text.Json;

namespace Evidentia.IntegrationTests.Infrastructure;

internal static class ProblemDetailsAssertions
{
    // Asserts the status and that errors[0].code is the expected catalog code; returns errors[0].
    public static async Task<JsonElement> ShouldBeProblemAsync(
        this HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedCode)
    {
        response.StatusCode.ShouldBe(expectedStatus);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement error = body.RootElement.GetProperty("errors")[0];
        error.GetProperty("code").GetString().ShouldBe(expectedCode);

        return error.Clone();
    }
}

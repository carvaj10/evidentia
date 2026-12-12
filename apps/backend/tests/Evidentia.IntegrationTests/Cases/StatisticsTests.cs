using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.IntegrationTests.Infrastructure;

namespace Evidentia.IntegrationTests.Cases;

public sealed class StatisticsTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Theory]
    [InlineData("/api/statistics/cases")]
    [InlineData("/api/statistics/users")]
    public async Task Statistics_Should_Return403_ForClients(string url)
    {
        // Arrange
        TestSession client = await SignInAsync();

        // Act
        HttpResponseMessage response = await client.Client.GetAsync(url);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Security.Forbidden");
    }

    [Fact]
    public async Task CaseStatistics_Should_CountCases_ForTheTeam()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        (await owner.Client.PostAsJsonAsync("/api/cases", new { title = "Counted" })).EnsureSuccessStatusCode();
        TestSession team = await SignInAsync(EvidentiaApiFactory.TeamEmail);

        // Act
        HttpResponseMessage response = await team.Client.GetAsync("/api/statistics/cases");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("total_cases").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        body.RootElement.GetProperty("by_status").GetProperty("draft").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task UserStatistics_Should_CountUsersByRole_ForTheTeam()
    {
        // Arrange
        TestSession team = await SignInAsync(EvidentiaApiFactory.TeamEmail);

        // Act
        HttpResponseMessage response = await team.Client.GetAsync("/api/statistics/users");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("team_users").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        body.RootElement.GetProperty("total_users").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
    }
}

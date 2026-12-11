using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.IntegrationTests.Infrastructure;
using static Evidentia.IntegrationTests.Evidences.EvidenceRequests;

namespace Evidentia.IntegrationTests.Cases;

public sealed class UpdateCaseTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task UpdateCase_Should_ReplaceTitleAndDescription_WhenTheOwnerEdits()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);

        // Act
        HttpResponseMessage response = await owner.Client.PutAsJsonAsync(
            $"/api/cases/{caseId}", new { title = "  Engine failure ", description = "It broke after two weeks." });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonElement @case = await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}");
        @case.GetProperty("title").GetString().ShouldBe("Engine failure");
        @case.GetProperty("description").GetString().ShouldBe("It broke after two weeks.");
    }

    [Fact]
    public async Task UpdateCase_Should_RemoveTheDescription_WhenNull()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        await owner.Client.PutAsJsonAsync($"/api/cases/{caseId}", new { title = "Title", description = "Something" });

        // Act
        HttpResponseMessage response = await owner.Client.PutAsJsonAsync(
            $"/api/cases/{caseId}", new { title = "Title", description = (string?)null });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonElement @case = await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}");
        @case.TryGetProperty("description", out JsonElement description).ShouldBeTrue();
        description.ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task UpdateCase_Should_Return403_ForAnInvitedPerson()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession guest = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        (await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = guest.Email })).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await guest.Client.PutAsJsonAsync($"/api/cases/{caseId}", new { title = "Hijacked" });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Cases.OnlyOwnerCanEdit");
    }

    [Fact]
    public async Task UpdateCase_Should_Return404_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);

        // Act
        HttpResponseMessage response = await stranger.Client.PutAsJsonAsync($"/api/cases/{caseId}", new { title = "Hijacked" });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    [Fact]
    public async Task UpdateCase_Should_Return400_WithoutATitle()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);

        // Act
        HttpResponseMessage response = await owner.Client.PutAsJsonAsync($"/api/cases/{caseId}", new { description = "Only this" });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation.Required");
    }
}

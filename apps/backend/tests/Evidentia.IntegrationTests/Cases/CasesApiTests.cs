using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Cases.PublicApi;
using Microsoft.Extensions.DependencyInjection;

namespace Evidentia.IntegrationTests.Cases;

// ICasesApi: what other modules (Analyses) read from Cases.
public sealed class CasesApiTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetAsync_Should_ReturnTheCase_WithItsDescription()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        HttpResponseMessage created = await owner.Client.PostAsJsonAsync(
            "/api/cases", new { title = "Motorbike warranty", description = "The engine failed after two weeks." });
        created.EnsureSuccessStatusCode();
        Guid caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // Act
        CaseSnapshot? snapshot = await GetAsync(caseId);

        // Assert
        snapshot.ShouldNotBeNull();
        snapshot.Id.ShouldBe(caseId);
        snapshot.Title.ShouldBe("Motorbike warranty");
        snapshot.Description.ShouldBe("The engine failed after two weeks.");
        snapshot.Status.ShouldBe("draft");
        snapshot.CreatedAt.ShouldNotBe(default);
    }

    [Fact]
    public async Task GetAsync_Should_ReturnNull_WhenTheCaseDoesNotExist()
    {
        // Act
        CaseSnapshot? snapshot = await GetAsync(Guid.NewGuid());

        // Assert
        snapshot.ShouldBeNull();
    }

    private async Task<CaseSnapshot?> GetAsync(Guid caseId)
    {
        using IServiceScope scope = Factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ICasesApi>().GetAsync(caseId);
    }
}

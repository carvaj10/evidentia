using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.IntegrationTests.Infrastructure;

namespace Evidentia.IntegrationTests.Cases;

// Who sees a case: its owner and the people the owner invited by email. Nobody else, and a case
// you can't see answers exactly like one that doesn't exist.
public sealed class CaseAccessTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Owner_Should_SeeTheCaseItCreated()
    {
        // Arrange
        TestSession owner = await SignInAsync();

        // Act
        Guid caseId = await CreateCaseAsync(owner, "Unpaid invoice");

        // Assert
        HttpResponseMessage response = await owner.Client.GetAsync($"/api/cases/{caseId}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("title").GetString().ShouldBe("Unpaid invoice");
        body.RootElement.GetProperty("status").GetString().ShouldBe("draft");

        JsonElement listed = await FindInListAsync(owner, caseId);
        listed.GetProperty("is_owner").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task Stranger_Should_GetNotFound_AndNotSeeTheCaseInTheList()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner, "Private dispute");

        // Act
        HttpResponseMessage response = await stranger.Client.GetAsync($"/api/cases/{caseId}");

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
        (await ListCaseIdsAsync(stranger)).ShouldNotContain(caseId);
    }

    [Fact]
    public async Task InvitedUser_Should_SeeTheCase_EvenIfInvitedWithDifferentCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        string inviteeEmail = NewEmail();
        Guid caseId = await CreateCaseAsync(owner, "Shared dispute");

        // Act - invited before ever signing in, with the email in upper case
        HttpResponseMessage invite = await owner.Client.PostAsJsonAsync(
            $"/api/cases/{caseId}/members",
            new { email = inviteeEmail.ToUpperInvariant() });

        // Assert
        invite.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        TestSession invitee = await SignInAsync(inviteeEmail);
        (await invitee.Client.GetAsync($"/api/cases/{caseId}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        JsonElement listed = await FindInListAsync(invitee, caseId);
        listed.GetProperty("is_owner").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Members_Should_ListTheInvitations_AndOnlyLetTheOwnerInvite()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession invitee = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner, "Members");
        await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = invitee.Email });

        // Act
        JsonElement ownerView = await GetMembersAsync(owner, caseId);
        JsonElement inviteeView = await GetMembersAsync(invitee, caseId);

        // Assert
        ownerView.GetProperty("owner_email").GetString().ShouldBe(owner.Email);
        ownerView.GetProperty("can_invite").GetBoolean().ShouldBeTrue();
        ownerView.GetProperty("members")[0].GetProperty("email").GetString().ShouldBe(invitee.Email);
        inviteeView.GetProperty("can_invite").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task InvitedUser_Should_NotBeAbleToInviteOthers()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession invitee = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner, "No re-sharing");
        await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = invitee.Email });

        // Act
        HttpResponseMessage response = await invitee.Client.PostAsJsonAsync(
            $"/api/cases/{caseId}/members",
            new { email = NewEmail() });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Cases.OnlyOwnerCanInvite");
    }

    [Fact]
    public async Task Stranger_Should_GetNotFound_WhenTryingToInvite()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner, "Not yours");

        // Act
        HttpResponseMessage response = await stranger.Client.PostAsJsonAsync(
            $"/api/cases/{caseId}/members",
            new { email = stranger.Email });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    [Fact]
    public async Task Invite_Should_RejectDuplicatesAndTheOwner()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        string inviteeEmail = NewEmail();
        Guid caseId = await CreateCaseAsync(owner, "Duplicates");
        await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = inviteeEmail });

        // Act
        HttpResponseMessage duplicate = await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = inviteeEmail });
        HttpResponseMessage self = await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = owner.Email });

        // Assert
        await duplicate.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Cases.AlreadyMember");
        await self.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Cases.CannotInviteOwner");
    }

    [Fact]
    public async Task CreateCase_Should_Return401_WithoutASession()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/cases", new { title = "Anonymous" });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Security.Unauthenticated");
    }

    [Fact]
    public async Task CreateCase_Should_Return400_WhenTheTitleIsMissing()
    {
        // Arrange
        TestSession owner = await SignInAsync();

        // Act
        HttpResponseMessage response = await owner.Client.PostAsJsonAsync("/api/cases", new { description = "No title" });

        // Assert
        JsonElement error = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation.Required");
        error.GetProperty("parameters").GetProperty("field").GetString().ShouldBe("title");
    }

    private static async Task<Guid> CreateCaseAsync(TestSession owner, string title)
    {
        HttpResponseMessage response = await owner.Client.PostAsJsonAsync("/api/cases", new { title });
        response.EnsureSuccessStatusCode();

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> GetMembersAsync(TestSession session, Guid caseId)
    {
        HttpResponseMessage response = await session.Client.GetAsync($"/api/cases/{caseId}/members");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.Clone();
    }

    private static async Task<List<JsonElement>> ListCasesAsync(TestSession session)
    {
        HttpResponseMessage response = await session.Client.GetAsync("/api/cases?page=1&page_size=100");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.Clone()).ToList();
    }

    private static async Task<List<Guid>> ListCaseIdsAsync(TestSession session) =>
        (await ListCasesAsync(session)).ConvertAll(item => item.GetProperty("id").GetGuid());

    private static async Task<JsonElement> FindInListAsync(TestSession session, Guid caseId) =>
        (await ListCasesAsync(session)).Single(item => item.GetProperty("id").GetGuid() == caseId);
}

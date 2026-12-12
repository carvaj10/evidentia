using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.Api.Extensions;
using Evidentia.Api.Middleware;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Identity.Domain.Users;
using Evidentia.Modules.Identity.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.IntegrationTests.Identity;

public sealed class AuthTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task SignIn_Should_StartAnHttpOnlySession_ThatMeRecognizes()
    {
        // Arrange
        string email = NewEmail();
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage signIn = await client.PostAsJsonAsync("/api/auth/google", new { credential = $"dev:{email}" });

        // Assert
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);
        string setCookie = signIn.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith(AuthenticationExtensions.SessionCookieName, StringComparison.Ordinal));
        setCookie.ShouldContain("httponly", Case.Insensitive);
        setCookie.ShouldContain("samesite=lax", Case.Insensitive);

        client.DefaultRequestHeaders.Add("Cookie", setCookie.Split(';')[0]);
        HttpResponseMessage me = await client.GetAsync("/api/auth/me");
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument body = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("email").GetString().ShouldBe(email);
        body.RootElement.GetProperty("role").GetString().ShouldBe("client");
    }

    [Fact]
    public async Task SignIn_Should_GiveTheTeamRole_WhenTheEmailIsInTheTeamList()
    {
        // Arrange - the list is compared case-insensitively
        TestSession team = await SignInAsync(EvidentiaApiFactory.TeamEmail.ToUpperInvariant());

        // Act
        HttpResponseMessage me = await team.Client.GetAsync("/api/auth/me");

        // Assert
        using JsonDocument body = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("role").GetString().ShouldBe("team");
    }

    [Fact]
    public async Task SignIn_Should_ReuseTheUser_OnLaterSignIns()
    {
        // Arrange
        string email = NewEmail();
        TestSession first = await SignInAsync(email);

        // Act
        TestSession second = await SignInAsync(email);

        // Assert
        second.UserId.ShouldBe(first.UserId);
        int users = await QueryDbAsync<IdentityDbContext, int>(db => db.Set<User>().CountAsync(u => u.Email == email));
        users.ShouldBe(1);
    }

    [Fact]
    public async Task SignIn_Should_Return401_WhenTheGoogleTokenIsInvalid()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/google", new { credential = "not-a-google-id-token" });

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Identity.InvalidGoogleToken");
    }

    [Fact]
    public async Task SignIn_Should_Return400_WhenTheCredentialIsMissing()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/google", new { });

        // Assert
        JsonElement error = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation.Required");
        error.GetProperty("parameters").GetProperty("field").GetString().ShouldBe("credential");
    }

    [Fact]
    public async Task UnsafeRequests_Should_Return400_WithoutTheClientHeader()
    {
        // Arrange - what a form posted from another site looks like
        HttpClient client = CreateClientWithoutClientHeader();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/google", new { credential = $"dev:{NewEmail()}" });

        // Assert
        JsonElement error = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Security.ClientHeaderRequired");
        error.GetProperty("parameters").GetProperty("header").GetString().ShouldBe(ClientHeaderMiddleware.HeaderName);
    }

    [Fact]
    public async Task Me_Should_Return401WithErrors_WhenThereIsNoSession()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/auth/me");

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Security.Unauthenticated");
    }

    [Fact]
    public async Task Logout_Should_ExpireTheSessionCookie()
    {
        // Arrange
        TestSession session = await SignInAsync();

        // Act
        HttpResponseMessage response = await session.Client.PostAsync("/api/auth/logout", content: null);

        // Assert - the browser deletes the cookie: an expired, empty value
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        string setCookie = response.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith(AuthenticationExtensions.SessionCookieName, StringComparison.Ordinal));
        setCookie.ShouldStartWith($"{AuthenticationExtensions.SessionCookieName}=;");
        setCookie.ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
    }
}

using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Evidentia.Api.Extensions;
using Evidentia.Api.Middleware;
using Evidentia.Common.Application.Authentication;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Presentation.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Evidentia.IntegrationTests.Infrastructure;

[Collection(IntegrationCollection.Name)]
public abstract class IntegrationTestBase(EvidentiaApiFactory factory)
{
    protected EvidentiaApiFactory Factory { get; } = factory;

    // Unique per call: every test works with its own users (the database is shared by the suite).
    protected static string NewEmail() => $"user-{Guid.NewGuid():N}@example.test";

    // Anonymous client that behaves like the frontend: it sends the X-Evidentia-Client header.
    // Cookies are handled by hand (see SignInAsync) so a test controls exactly which session it uses.
    protected HttpClient CreateClient()
    {
        HttpClient client = CreateClientWithoutClientHeader();
        client.DefaultRequestHeaders.Add(ClientHeaderMiddleware.HeaderName, "integration-tests");

        return client;
    }

    // Like a forged cross-site request: no client header.
    protected HttpClient CreateClientWithoutClientHeader() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    // Signs in through the real endpoint with a "dev:{email}" credential (Identity:DevSignIn is
    // enabled for the tests) and returns a client that carries the session cookie.
    protected async Task<TestSession> SignInAsync(string? email = null)
    {
        email ??= NewEmail();
        HttpClient client = CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/auth/google", new { credential = $"dev:{email}" });
        response.EnsureSuccessStatusCode();

        string cookie = response.Headers.GetValues("Set-Cookie")
            .Select(header => header.Split(';')[0])
            .Single(pair => pair.StartsWith($"{AuthenticationExtensions.SessionCookieName}=", StringComparison.Ordinal));
        client.DefaultRequestHeaders.Add("Cookie", cookie);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Guid userId = body.RootElement.GetProperty("id").GetGuid();

        return new TestSession(userId, EmailAddress.Normalize(email), cookie, client);
    }

    // Application level (validation + handler), the default for behavior tests. Handlers that
    // read ICurrentUser need the overloads that take a user.
    protected Task<Result> SendAsync(ICommand command, TestSession? user = null) =>
        RunAsync(user, sender => sender.Send(command));

    protected Task<Result<TResponse>> SendAsync<TResponse>(ICommand<TResponse> command, TestSession? user = null) =>
        RunAsync(user, sender => sender.Send(command));

    protected Task<Result<TResponse>> QueryAsync<TResponse>(IQuery<TResponse> query, TestSession? user = null) =>
        RunAsync(user, sender => sender.Send(query));

    // Reads persisted state straight from a module's DbContext (use Set<T>()).
    protected async Task<T> QueryDbAsync<TDbContext, T>(Func<TDbContext, Task<T>> query)
        where TDbContext : DbContext
    {
        using IServiceScope scope = Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<TDbContext>());
    }

    // Outside HTTP there is no request: the user is placed where ICurrentUser reads it, with the
    // same claims as the session cookie plus the role the claims transformation would add.
    private async Task<TResult> RunAsync<TResult>(TestSession? user, Func<ISender, Task<TResult>> send)
    {
        using IServiceScope scope = Factory.Services.CreateScope();
        IHttpContextAccessor httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();

        if (user is not null)
        {
            ClaimsPrincipal principal = SessionPrincipal.Create(user.UserId, user.Email, user.Email);
            string role = user.Email == EvidentiaApiFactory.TeamEmail ? Roles.Team : Roles.Client;
            ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(ClaimTypes.Role, role));

            httpContextAccessor.HttpContext = new DefaultHttpContext { User = principal, RequestServices = scope.ServiceProvider };
        }

        try
        {
            return await send(scope.ServiceProvider.GetRequiredService<ISender>());
        }
        finally
        {
            httpContextAccessor.HttpContext = null;
        }
    }
}

namespace Evidentia.IntegrationTests.Infrastructure;

// A signed-in user: Client already sends the session cookie and the client header on every
// request; Cookie is for the SignalR connection (EvidentiaApiFactory.CreateHubConnection).
public sealed record TestSession(Guid UserId, string Email, string Cookie, HttpClient Client);

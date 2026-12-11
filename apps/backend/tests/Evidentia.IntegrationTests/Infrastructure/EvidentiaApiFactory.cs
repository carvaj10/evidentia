using Evidentia.Api.Middleware;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Evidentia.IntegrationTests.Infrastructure;

// The real API (every module, Wolverine, SignalR with the Redis backplane) against throwaway
// PostgreSQL and Redis containers, started ONCE for the whole suite (IntegrationCollection).
// Never build a second factory or start other containers: extend this one.
public sealed class EvidentiaApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // In Identity:TeamEmails (see ConfigureWebHost): signs in with the "team" role.
    public const string TeamEmail = "team@evidentia.test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("evidentia")
        .WithUsername("evidentia")
        .WithPassword("evidentia")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine")
        .Build();

    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), $"evidentia-it-{Guid.NewGuid():N}");

    // document-engine and ai-engine, simulated (see EngineSimulator).
    public EngineSimulator Engines { get; } = new();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), Engines.StartAsync());
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _redis.DisposeAsync().AsTask(), Engines.DisposeAsync().AsTask());

        if (Directory.Exists(_storageRoot))
        {
            Directory.Delete(_storageRoot, recursive: true);
        }
    }

    // SignalR client wired to the in-memory test server (long polling: TestServer has no real
    // sockets). Pass the session of a signed-in user (IntegrationTestBase.SignInAsync); without
    // one the hub answers 401. Remember to DisposeAsync it.
    public HubConnection CreateHubConnection(string hubRoute, TestSession? session)
    {
        return new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, hubRoute.TrimStart('/')), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                options.Headers[ClientHeaderMiddleware.HeaderName] = "integration-tests";

                if (session is not null)
                {
                    options.Headers["Cookie"] = session.Cookie;
                }
            })
            .Build();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Cache", _redis.GetConnectionString());
        builder.UseSetting("Storage:RootPath", _storageRoot);

        // Dev sign-in lets the tests use "dev:{email}" credentials instead of real Google ID tokens,
        // see IntegrationTestBase.SignInAsync. The client id only matters for invalid-token tests.
        // UseSetting reaches the app as command-line arguments, which beat the modules.*.json files.
        builder.UseSetting("Identity:DevSignIn:Enabled", "true");
        builder.UseSetting("Identity:Google:ClientId", "integration-tests.apps.googleusercontent.com");
        builder.UseSetting("Identity:TeamEmails:0", TeamEmail);

        // The engines are simulated: no test reaches a real one (they may be running on this
        // machine). Uploads stay "uploaded" until a test stubs the engine and asks for the
        // extraction, so no background work runs behind a test's back.
        builder.UseSetting("Evidences:DocumentEngine:BaseUrl", Engines.DocumentEngineUrl);
        builder.UseSetting("Evidences:DocumentEngine:ExtractOnUpload", "false");
        builder.UseSetting("Analyses:AiEngine:BaseUrl", Engines.AiEngineUrl);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Evidentia.IntegrationTests.Infrastructure;

// Stands in for document-engine and ai-engine: tests never call the real engines (nor Claude).
// One WireMock container serves both, each under its own path (EvidentiaApiFactory points
// Evidences:DocumentEngine:BaseUrl and Analyses:AiEngine:BaseUrl here).
//
// Stubs live for the whole test run and every test shares them, so a stub must match on ids
// the test created itself (an evidence_id, a case id). A request that no stub matches gets 404.
public sealed class EngineSimulator : IAsyncDisposable
{
    public const string DocumentEnginePath = "document-engine";
    public const string AiEnginePath = "ai-engine";

    private const int Port = 8080;

    // The wire format of the engines, like JsonDefaults: snake_case properties and enums.
    private static readonly JsonSerializerOptions EngineJson = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private readonly IContainer _container = new ContainerBuilder("wiremock/wiremock:3.13.1")
        .WithPortBinding(Port, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer()
            .UntilHttpRequestIsSucceeded(request => request.ForPort(Port).ForPath("/__admin/mappings")))
        .Build();

    private HttpClient? _admin;

    public string DocumentEngineUrl => new Uri(BaseAddress, $"{DocumentEnginePath}/").ToString();

    public string AiEngineUrl => new Uri(BaseAddress, $"{AiEnginePath}/").ToString();

    private Uri BaseAddress => new($"http://{_container.Hostname}:{_container.GetMappedPublicPort(Port)}/");

    private HttpClient Admin => _admin ??= new HttpClient { BaseAddress = new Uri(BaseAddress, "__admin/") };

    public Task StartAsync() => _container.StartAsync();

    // POST {path} whose JSON body contains every property of requestMatch (snake_case; extra
    // properties in the request are ignored) answers status with responseBody as JSON.
    public async Task StubPostAsync(string path, object requestMatch, HttpStatusCode status, object? responseBody = null)
    {
        var response = new JsonObject
        {
            ["status"] = (int)status,
            ["headers"] = new JsonObject { ["Content-Type"] = "application/json" },
        };

        if (responseBody is not null)
        {
            response["jsonBody"] = JsonSerializer.SerializeToNode(responseBody, EngineJson);
        }

        var mapping = new JsonObject
        {
            ["request"] = new JsonObject
            {
                ["method"] = "POST",
                ["urlPath"] = $"/{path.TrimStart('/')}",
                ["bodyPatterns"] = new JsonArray(new JsonObject
                {
                    ["equalToJson"] = JsonSerializer.SerializeToNode(requestMatch, EngineJson),
                    ["ignoreExtraElements"] = true,
                    ["ignoreArrayOrder"] = true,
                }),
            },
            ["response"] = response,
        };

        HttpResponseMessage created = await Admin.PostAsJsonAsync("mappings", mapping);
        created.EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync()
    {
        _admin?.Dispose();
        await _container.DisposeAsync();
    }
}

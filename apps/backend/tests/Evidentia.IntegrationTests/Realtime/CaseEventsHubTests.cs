using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Infrastructure.Realtime;
using Evidentia.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Evidentia.IntegrationTests.Realtime;

public sealed class CaseEventsHubTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task PublishAsync_Should_DeliverContractShapedEvent_WhenClientJoinedTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, owner);
        connection.On<JsonElement>(nameof(ICaseEventsClient.ReceiveCaseEvent), caseEvent => received.TrySetResult(caseEvent));
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), caseId);

        ICaseEventPublisher publisher = Factory.Services.GetRequiredService<ICaseEventPublisher>();

        // Act
        await publisher.PublishAsync(caseId, CaseEventTypes.EvidenceProcessed, new { EvidenceId = Guid.NewGuid() });

        // Assert - same shape as packages/contracts/event.schema.json
        JsonElement caseEvent = await received.Task.WaitAsync(Timeout);
        caseEvent.GetProperty("type").GetString().ShouldBe(CaseEventTypes.EvidenceProcessed);
        caseEvent.GetProperty("case_id").GetGuid().ShouldBe(caseId);
        caseEvent.GetProperty("timestamp").GetDateTime().ShouldNotBe(default);
        caseEvent.GetProperty("payload").GetProperty("evidence_id").GetGuid().ShouldNotBe(Guid.Empty);
    }

    [Fact]
    public async Task PublishAsync_Should_NotDeliver_WhenClientWatchesAnotherCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid watchedCaseId = await CreateCaseAsync(owner);
        var otherCaseId = Guid.NewGuid();
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, owner);
        connection.On<JsonElement>(nameof(ICaseEventsClient.ReceiveCaseEvent), caseEvent => received.TrySetResult(caseEvent));
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), watchedCaseId);

        ICaseEventPublisher publisher = Factory.Services.GetRequiredService<ICaseEventPublisher>();

        // Act
        await publisher.PublishAsync(otherCaseId, CaseEventTypes.ReportReady);

        // Assert
        Task winner = await Task.WhenAny(received.Task, Task.Delay(TimeSpan.FromSeconds(2)));
        winner.ShouldNotBe(received.Task);
    }

    [Fact]
    public async Task StartAsync_Should_Fail_WithoutASession()
    {
        // Arrange
        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, session: null);

        // Act
        HttpRequestException exception = await Should.ThrowAsync<HttpRequestException>(() => connection.StartAsync());

        // Assert
        exception.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task JoinCase_Should_Fail_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);

        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, stranger);
        await connection.StartAsync();

        // Act
        HubException exception = await Should.ThrowAsync<HubException>(
            () => connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), caseId));

        // Assert
        exception.Message.ShouldContain(CaseEventsHub.CaseNotFoundMessage);
    }

    private static async Task<Guid> CreateCaseAsync(TestSession owner)
    {
        HttpResponseMessage response = await owner.Client.PostAsJsonAsync("/api/cases", new { title = "Realtime" });
        response.EnsureSuccessStatusCode();

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetGuid();
    }
}

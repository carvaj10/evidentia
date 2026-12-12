using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Infrastructure.Realtime;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using static Evidentia.IntegrationTests.Evidences.EvidenceRequests;

namespace Evidentia.IntegrationTests.Evidences;

// The extraction end to end: API → Wolverine → DocumentEngineClient (with its resilience
// pipeline) → the simulated document-engine → pages stored and read back.
public sealed class EvidenceExtractionTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task RequestExtraction_Should_StoreThePages_WhenTheEngineReadsTheFile()
    {
        // Arrange - the stub only answers the request the contract describes
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await Factory.Engines.StubPostAsync(
            $"{EngineSimulator.DocumentEnginePath}/extract",
            new
            {
                EvidenceId = evidenceId,
                CaseId = caseId,
                StoragePath = $"cases/{caseId:D}/evidences/{evidenceId:D}.pdf",
                Type = "pdf",
                ContentType = "application/pdf",
            },
            HttpStatusCode.OK,
            new { Pages = new[] { new { Number = 1, Text = "Invoice 001" }, new { Number = 2, Text = "Warranty: 12 months" } } });

        // Act
        HttpResponseMessage response = await RequestExtractionAsync(owner, caseId, evidenceId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForStatusAsync(evidenceId, EvidenceStatus.Processed);

        JsonElement evidence = await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences/{evidenceId}");
        evidence.GetProperty("status").GetString().ShouldBe("processed");
        evidence.GetProperty("extracted_text").GetString().ShouldBe("Invoice 001\n\nWarranty: 12 months");
        evidence.GetProperty("metadata").GetProperty("pages").GetInt32().ShouldBe(2);
        evidence.GetProperty("failure_code").ValueKind.ShouldBe(JsonValueKind.Null);
        JsonElement[] pages = [.. evidence.GetProperty("pages").EnumerateArray()];
        pages.Select(p => p.GetProperty("number").GetInt32()).ShouldBe([1, 2]);
        pages.Select(p => p.GetProperty("text").GetString()).ShouldBe(["Invoice 001", "Warranty: 12 months"]);

        JsonElement summary = (await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences"))[0];
        summary.GetProperty("metadata").GetProperty("pages").GetInt32().ShouldBe(2);
        summary.TryGetProperty("extracted_text", out _).ShouldBeFalse();
        summary.TryGetProperty("pages", out _).ShouldBeFalse();
        summary.GetProperty("updated_at").GetDateTime().ShouldBeGreaterThan(summary.GetProperty("created_at").GetDateTime());
    }

    [Fact]
    public async Task Extraction_Should_NotifyTheCase_WhenProcessed()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await StubPagesAsync(evidenceId, "Invoice 001");
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, owner);
        connection.On<JsonElement>(nameof(ICaseEventsClient.ReceiveCaseEvent), caseEvent =>
        {
            if (caseEvent.GetProperty("type").GetString() == CaseEventTypes.EvidenceProcessed)
            {
                received.TrySetResult(caseEvent);
            }
        });
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), caseId);

        // Act
        await RequestExtractionAsync(owner, caseId, evidenceId);

        // Assert
        JsonElement caseEvent = await received.Task.WaitAsync(Timeout);
        caseEvent.GetProperty("payload").GetProperty("evidence_id").GetGuid().ShouldBe(evidenceId);
        caseEvent.GetProperty("payload").GetProperty("pages").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task RequestExtraction_Should_MarkFailed_WhenTheEngineCannotReadTheFile()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await Factory.Engines.StubPostAsync(
            $"{EngineSimulator.DocumentEnginePath}/extract",
            new { EvidenceId = evidenceId },
            HttpStatusCode.UnprocessableEntity,
            new { Detail = "encrypted pdf" });

        // Act
        await RequestExtractionAsync(owner, caseId, evidenceId);

        // Assert
        Evidence evidence = await WaitForStatusAsync(evidenceId, EvidenceStatus.Failed);
        evidence.FailureCode.ShouldBe("Evidences.ExtractionFailed");
        evidence.Pages.ShouldBeEmpty();

        // The reason reaches the client, so it survives a page reload.
        JsonElement detail = await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences/{evidenceId}");
        detail.GetProperty("failure_code").GetString().ShouldBe("Evidences.ExtractionFailed");
        detail.GetProperty("pages").GetArrayLength().ShouldBe(0);
        JsonElement summary = (await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences"))[0];
        summary.GetProperty("failure_code").GetString().ShouldBe("Evidences.ExtractionFailed");
    }

    [Fact]
    public async Task RequestExtraction_Should_MarkFailed_WhenTheEngineDoesNotAnswer()
    {
        // Arrange - no stub: the simulator answers 404, like an engine without /extract
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);

        // Act
        await RequestExtractionAsync(owner, caseId, evidenceId);

        // Assert
        Evidence evidence = await WaitForStatusAsync(evidenceId, EvidenceStatus.Failed);
        evidence.FailureCode.ShouldBe("Evidences.DocumentEngineUnavailable");

        // A failed extraction can be asked for again.
        HttpResponseMessage retry = await RequestExtractionAsync(owner, caseId, evidenceId);
        retry.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task RequestExtraction_Should_Return409_WhenAlreadyProcessed()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await StubPagesAsync(evidenceId, "Invoice");
        await RequestExtractionAsync(owner, caseId, evidenceId);
        await WaitForStatusAsync(evidenceId, EvidenceStatus.Processed);

        // Act
        HttpResponseMessage response = await RequestExtractionAsync(owner, caseId, evidenceId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Evidences.InvalidStatus");
    }

    [Fact]
    public async Task RequestExtraction_Should_Return404_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);

        // Act
        HttpResponseMessage response = await RequestExtractionAsync(stranger, caseId, evidenceId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    [Fact]
    public async Task GetEvidence_Should_Return404_ForAnEvidenceOfAnotherCase()
    {
        // Arrange - both cases are the user's
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid otherCaseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);

        // Act
        HttpResponseMessage response = await owner.Client.GetAsync(
            new Uri($"/api/cases/{otherCaseId}/evidences/{evidenceId}", UriKind.Relative));

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Evidences.NotFound");
    }

    private static Task<HttpResponseMessage> RequestExtractionAsync(TestSession user, Guid caseId, Guid evidenceId) =>
        user.Client.PostAsync(new Uri($"/api/cases/{caseId}/evidences/{evidenceId}/extract", UriKind.Relative), content: null);

    private Task StubPagesAsync(Guid evidenceId, params string[] pages) =>
        Factory.Engines.StubPostAsync(
            $"{EngineSimulator.DocumentEnginePath}/extract",
            new { EvidenceId = evidenceId },
            HttpStatusCode.OK,
            new { Pages = pages.Select((text, index) => new { Number = index + 1, Text = text }) });

    private async Task<Evidence> WaitForStatusAsync(Guid evidenceId, EvidenceStatus status)
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        while (true)
        {
            Evidence evidence = await QueryDbAsync<EvidencesDbContext, Evidence>(db =>
                db.Set<Evidence>().AsNoTracking().Include(e => e.Pages).SingleAsync(e => e.Id == evidenceId));

            if (evidence.Status == status)
            {
                return evidence;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation.Token);
        }
    }
}

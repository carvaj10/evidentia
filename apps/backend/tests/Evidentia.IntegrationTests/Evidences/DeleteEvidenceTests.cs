using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Application.Storage;
using Evidentia.Common.Infrastructure.Realtime;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Analyses.Infrastructure.Database;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Evidentia.IntegrationTests.Evidences.EvidenceRequests;

namespace Evidentia.IntegrationTests.Evidences;

public sealed class DeleteEvidenceTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task DeleteEvidence_Should_RemoveTheRowAndTheFile_AndAllowUploadingItAgain()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        byte[] content = Pdf(Guid.NewGuid().ToString());
        HttpResponseMessage uploaded = await UploadAsync(owner.Client, caseId, "invoice.pdf", content);
        Guid evidenceId = (await ReadJsonAsync(uploaded)).GetProperty("id").GetGuid();
        string storagePath = $"cases/{caseId:D}/evidences/{evidenceId:D}.pdf";
        (await FileExistsAsync(storagePath)).ShouldBeTrue();

        // Act
        HttpResponseMessage response = await DeleteAsync(owner, caseId, evidenceId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await (await owner.Client.GetAsync(new Uri($"/api/cases/{caseId}/evidences/{evidenceId}", UriKind.Relative)))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "Evidences.NotFound");
        (await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences")).GetArrayLength().ShouldBe(0);
        await WaitUntilAsync(async () => !await FileExistsAsync(storagePath));

        HttpResponseMessage again = await UploadAsync(owner.Client, caseId, "invoice.pdf", content);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeleteEvidence_Should_NotifyTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, owner);
        connection.On<JsonElement>(nameof(ICaseEventsClient.ReceiveCaseEvent), caseEvent =>
        {
            if (caseEvent.GetProperty("type").GetString() == CaseEventTypes.EvidenceDeleted)
            {
                received.TrySetResult(caseEvent);
            }
        });
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), caseId);

        // Act
        await DeleteAsync(owner, caseId, evidenceId);

        // Assert
        JsonElement caseEvent = await received.Task.WaitAsync(Timeout);
        caseEvent.GetProperty("payload").GetProperty("evidence_id").GetGuid().ShouldBe(evidenceId);
    }

    [Fact]
    public async Task DeleteEvidence_Should_LetAnInvitedPersonDeleteWhatTheyUploaded_ButNotTheRest()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession guest = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        (await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = guest.Email })).EnsureSuccessStatusCode();
        Guid ownersEvidence = await UploadPdfAsync(owner, caseId, "owner.pdf");
        Guid guestsEvidence = await UploadPdfAsync(guest, caseId, "guest.pdf");

        // Act
        HttpResponseMessage notTheirs = await DeleteAsync(guest, caseId, ownersEvidence);
        HttpResponseMessage theirs = await DeleteAsync(guest, caseId, guestsEvidence);

        // Assert
        await notTheirs.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Evidences.CannotDelete");
        theirs.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteEvidence_Should_LetTheOwnerDeleteWhatAGuestUploaded()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession guest = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        (await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = guest.Email })).EnsureSuccessStatusCode();
        Guid guestsEvidence = await UploadPdfAsync(guest, caseId);

        // Act
        HttpResponseMessage response = await DeleteAsync(owner, caseId, guestsEvidence);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteEvidence_Should_Return409_WhileTheEngineReadsIt()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await QueryDbAsync<EvidencesDbContext, int>(db => db.Database.ExecuteSqlAsync(
            $"UPDATE evidences.evidences SET status = 'processing' WHERE id = {evidenceId}"));

        // Act
        HttpResponseMessage response = await DeleteAsync(owner, caseId, evidenceId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Evidences.InvalidStatus");
    }

    [Fact]
    public async Task DeleteEvidence_Should_Return409_WhileTheCaseIsBeingAnalyzed()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await InsertRunAsync(caseId, DateTime.UtcNow);

        // Act
        HttpResponseMessage response = await DeleteAsync(owner, caseId, evidenceId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Evidences.AnalysisInProgress");
    }

    [Fact]
    public async Task DeleteEvidence_Should_IgnoreAnAnalysisThatStoppedMoving()
    {
        // Arrange - its background work died an hour ago
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);
        await InsertRunAsync(caseId, DateTime.UtcNow.AddHours(-1));

        // Act
        HttpResponseMessage response = await DeleteAsync(owner, caseId, evidenceId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteEvidence_Should_Return404_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid evidenceId = await UploadPdfAsync(owner, caseId);

        // Act
        HttpResponseMessage response = await DeleteAsync(stranger, caseId, evidenceId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    private static Task<HttpResponseMessage> DeleteAsync(TestSession user, Guid caseId, Guid evidenceId) =>
        user.Client.DeleteAsync(new Uri($"/api/cases/{caseId}/evidences/{evidenceId}", UriKind.Relative));

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        while (!await condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation.Token);
        }
    }

    private async Task<bool> FileExistsAsync(string storagePath)
    {
        using IServiceScope scope = Factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IFileStorage>().ExistsAsync(storagePath);
    }

    // A queued run written without its background work.
    private Task InsertRunAsync(Guid caseId, DateTime updatedAt) =>
        QueryDbAsync<AnalysesDbContext, int>(db => db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO analyses.analysis_runs
                 (id, case_id, requested_by, status, step, documents_analyzed, documents_total, created_at, updated_at)
             VALUES
                 ({Guid.CreateVersion7()}, {caseId}, {Guid.NewGuid()}, 'queued', 'documents', 0, 0, {updatedAt}, {updatedAt})
             """));
}

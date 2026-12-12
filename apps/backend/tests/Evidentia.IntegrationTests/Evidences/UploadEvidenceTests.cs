using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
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

public sealed class UploadEvidenceTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Upload_Should_StoreTheFile_AndListIt()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        byte[] content = Pdf("invoice 001");

        // Act
        HttpResponseMessage response = await UploadAsync(owner.Client, caseId, "Invoice 001.pdf", content);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Guid evidenceId = (await ReadJsonAsync(response)).GetProperty("id").GetGuid();

        JsonElement[] evidences = [.. (await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences")).EnumerateArray()];
        JsonElement evidence = evidences.ShouldHaveSingleItem();
        evidence.GetProperty("id").GetGuid().ShouldBe(evidenceId);
        evidence.GetProperty("case_id").GetGuid().ShouldBe(caseId);
        evidence.GetProperty("type").GetString().ShouldBe("pdf");
        evidence.GetProperty("file_name").GetString().ShouldBe("Invoice 001.pdf");
        evidence.GetProperty("sha256").GetString().ShouldBe(Convert.ToHexStringLower(SHA256.HashData(content)));
        evidence.GetProperty("status").GetString().ShouldBe("uploaded");
        evidence.GetProperty("metadata").ValueKind.ShouldBe(JsonValueKind.Null);
        evidence.GetProperty("content_type").GetString().ShouldBe("application/pdf");
        evidence.GetProperty("size_bytes").GetInt64().ShouldBe(content.Length);
        evidence.GetProperty("failure_code").ValueKind.ShouldBe(JsonValueKind.Null);
        DateTime createdAt = evidence.GetProperty("created_at").GetDateTime();
        createdAt.ShouldBe(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        evidence.GetProperty("updated_at").GetDateTime().ShouldBeGreaterThanOrEqualTo(createdAt);
        evidence.TryGetProperty("pages", out _).ShouldBeFalse();

        // Not processed yet: no text, no pages.
        JsonElement detail = await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences/{evidenceId}");
        detail.GetProperty("extracted_text").ValueKind.ShouldBe(JsonValueKind.Null);
        detail.GetProperty("pages").GetArrayLength().ShouldBe(0);
        detail.GetProperty("size_bytes").GetInt64().ShouldBe(content.Length);
        detail.GetProperty("created_at").GetDateTime().ShouldBe(createdAt);

        // Native enums, row version and the path built from the ids, straight from the table.
        Evidence stored = await QueryDbAsync<EvidencesDbContext, Evidence>(db =>
            db.Set<Evidence>().AsNoTracking().SingleAsync(e => e.Id == evidenceId));
        stored.UploadedBy.ShouldBe(owner.UserId);
        stored.SizeBytes.ShouldBe(content.Length);
        stored.ContentType.ShouldBe("application/pdf");
        stored.StoragePath.ShouldBe($"cases/{caseId:D}/evidences/{evidenceId:D}.pdf");
    }

    [Fact]
    public async Task Content_Should_ReturnTheOriginalFile_AsAnAttachment()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        byte[] content = Pdf("warranty");
        HttpResponseMessage upload = await UploadAsync(owner.Client, caseId, "warranty.pdf", content);
        Guid evidenceId = (await ReadJsonAsync(upload)).GetProperty("id").GetGuid();

        // Act
        HttpResponseMessage response = await owner.Client.GetAsync(
            new Uri($"/api/cases/{caseId}/evidences/{evidenceId}/content", UriKind.Relative));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync()).ShouldBe(content);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition.FileNameStar.ShouldBe("warranty.pdf");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
    }

    [Fact]
    public async Task Upload_Should_Return401_WithoutASession()
    {
        // Act
        HttpResponseMessage response = await UploadAsync(CreateClient(), Guid.NewGuid(), "invoice.pdf", Pdf("x"));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Upload_Should_Return404_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);

        // Act
        HttpResponseMessage response = await UploadAsync(stranger.Client, caseId, "invoice.pdf", Pdf("x"));

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    [Fact]
    public async Task Invitee_Should_UploadAndSeeEvidence_ButAStrangerShouldNot()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession invitee = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        (await owner.Client.PostAsJsonAsync($"/api/cases/{caseId}/members", new { email = invitee.Email })).EnsureSuccessStatusCode();

        // Act
        Guid evidenceId = await UploadPdfAsync(invitee, caseId, "chat.pdf");

        // Assert
        HttpResponseMessage ownerView = await owner.Client.GetAsync(new Uri($"/api/cases/{caseId}/evidences/{evidenceId}", UriKind.Relative));
        ownerView.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage strangerList = await stranger.Client.GetAsync(new Uri($"/api/cases/{caseId}/evidences", UriKind.Relative));
        await strangerList.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");

        HttpResponseMessage strangerContent = await stranger.Client.GetAsync(
            new Uri($"/api/cases/{caseId}/evidences/{evidenceId}/content", UriKind.Relative));
        await strangerContent.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    [Fact]
    public async Task Upload_Should_Return400_WithoutAFile()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        var form = new MultipartFormDataContent { { new StringContent("value"), "other" } };

        // Act
        HttpResponseMessage response = await owner.Client.PostAsync(new Uri($"/api/cases/{caseId}/evidences", UriKind.Relative), form);

        // Assert
        JsonElement error = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation.Required");
        error.GetProperty("parameters").GetProperty("field").GetString().ShouldBe("file");
    }

    [Theory]
    [InlineData("setup.exe", "Validation.UnsupportedFileType")]
    [InlineData("photo.png", "Evidences.ContentMismatch")]
    public async Task Upload_Should_Return400_WhenTheFileIsNotAcceptable(string fileName, string expectedCode)
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);

        // Act - PDF bytes in both cases
        HttpResponseMessage response = await UploadAsync(owner.Client, caseId, fileName, Pdf("x"));

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, expectedCode);
    }

    [Fact]
    public async Task Upload_Should_Return409_WhenTheCaseAlreadyHasTheSameFile()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        byte[] content = Pdf("same bytes");
        (await UploadAsync(owner.Client, caseId, "first.pdf", content)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await UploadAsync(owner.Client, caseId, "second.pdf", content);

        // Assert
        JsonElement error = await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Evidences.Duplicate");
        error.GetProperty("parameters").GetProperty("fileName").GetString().ShouldBe("first.pdf");
    }

    [Fact]
    public async Task Upload_Should_NotifyTheCase_InRealTime()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, owner);
        connection.On<JsonElement>(nameof(ICaseEventsClient.ReceiveCaseEvent), caseEvent =>
        {
            if (caseEvent.GetProperty("type").GetString() == CaseEventTypes.EvidenceUploaded)
            {
                received.TrySetResult(caseEvent);
            }
        });
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), caseId);

        // Act
        Guid evidenceId = await UploadPdfAsync(owner, caseId);

        // Assert
        JsonElement caseEvent = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        caseEvent.GetProperty("case_id").GetGuid().ShouldBe(caseId);
        caseEvent.GetProperty("payload").GetProperty("evidence_id").GetGuid().ShouldBe(evidenceId);
    }
}

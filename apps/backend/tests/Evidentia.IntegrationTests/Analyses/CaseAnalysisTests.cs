using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.Common.Application.Realtime;
using Evidentia.Common.Infrastructure.Realtime;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Analyses.Infrastructure.Database;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using static Evidentia.IntegrationTests.Evidences.EvidenceRequests;

namespace Evidentia.IntegrationTests.Analyses;

// "Analyze" end to end: API → Wolverine (one message per step) → AiEngineClient → the simulated
// ai-engine → CitationVerifier → analyses stored and read back, with the realtime events.
public sealed class CaseAnalysisTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    private const string Description = "The engine broke down two weeks after I bought the motorbike.";
    private const string InvoiceText = "Invoice 001. The warranty covers the engine for 12 months.";
    private const string ChatText = "Seller: the warranty does not cover the engine.";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task Analyze_Should_AnalyzeEachDocument_ThenTheCase_KeepingOnlyCitationsFoundInTheText()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        Guid invoiceId = await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        Guid chatId = await ProcessedEvidenceAsync(owner, caseId, "chat.pdf", ChatText);
        await StubDocumentAnalysisAsync(invoiceId, "covers the engine for 12 months");
        await StubDocumentAnalysisAsync(chatId, "does not cover the engine");
        await StubCaseAnalysisAsync(caseId, invoiceId, chatId);

        // Act
        HttpResponseMessage response = await AnalyzeAsync(owner, caseId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        Guid runId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        JsonElement analyses = await WaitForRunAsync(owner, caseId, "completed");
        JsonElement run = analyses.GetProperty("latest_run");
        run.GetProperty("id").GetGuid().ShouldBe(runId);
        run.GetProperty("step").GetString().ShouldBe("case");
        run.GetProperty("documents_analyzed").GetInt32().ShouldBe(2);
        run.GetProperty("documents_total").GetInt32().ShouldBe(2);
        run.GetProperty("failure_code").ValueKind.ShouldBe(JsonValueKind.Null);

        JsonElement[] items = [.. analyses.GetProperty("items").EnumerateArray()];
        items.Length.ShouldBe(4);

        JsonElement invoice = items.Single(i => i.GetProperty("evidence_id").ValueKind != JsonValueKind.Null
            && i.GetProperty("evidence_id").GetGuid() == invoiceId);
        invoice.GetProperty("scope").GetString().ShouldBe("document");
        invoice.GetProperty("agent").GetString().ShouldBe("investigator");
        invoice.GetProperty("confidence").GetDouble().ShouldBe(0.8);
        JsonElement finding = invoice.GetProperty("findings").EnumerateArray().ShouldHaveSingleItem();
        finding.GetProperty("title").GetString().ShouldBe("Warranty");
        finding.GetProperty("severity").GetString().ShouldBe("high");
        finding.GetProperty("evidence_ids").EnumerateArray().Select(e => e.GetGuid()).ShouldBe([invoiceId]);
        JsonElement citation = finding.GetProperty("citations").EnumerateArray().ShouldHaveSingleItem();
        citation.GetProperty("source").GetString().ShouldBe("evidence");
        citation.GetProperty("page").GetInt32().ShouldBe(1);
        invoice.GetProperty("gaps").EnumerateArray().ShouldHaveSingleItem().GetProperty("title").GetString().ShouldBe("No written complaint");

        JsonElement[] caseAnalyses = [.. items.Where(i => i.GetProperty("scope").GetString() == "case")];
        caseAnalyses.Select(a => a.GetProperty("agent").GetString()).ShouldBe(["investigator", "contractual"], ignoreOrder: true);
        JsonElement contradiction = caseAnalyses
            .Single(a => a.GetProperty("agent").GetString() == "investigator")
            .GetProperty("contradictions").EnumerateArray().ShouldHaveSingleItem();
        contradiction.GetProperty("evidence_ids").EnumerateArray().Select(e => e.GetGuid()).ShouldBe([invoiceId, chatId], ignoreOrder: true);
        caseAnalyses.ShouldAllBe(a => !a.GetProperty("stale").GetBoolean());

        JsonElement timelineEvent = caseAnalyses
            .Single(a => a.GetProperty("agent").GetString() == "contractual")
            .GetProperty("timeline").EnumerateArray().ShouldHaveSingleItem();
        timelineEvent.GetProperty("citations").EnumerateArray().ShouldHaveSingleItem().GetProperty("source").GetString().ShouldBe("description");
    }

    [Fact]
    public async Task Analyze_Should_NotifyTheCase_StepByStep()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        Guid invoiceId = await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        await StubDocumentAnalysisAsync(invoiceId, "covers the engine for 12 months");
        await StubCaseAnalysisAsync(caseId, invoiceId, invoiceId);

        // Each event comes from its own background handler: they may arrive in any order.
        var events = new ConcurrentQueue<JsonElement>();
        var allArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using HubConnection connection = Factory.CreateHubConnection(CaseEventsHub.Route, owner);
        connection.On<JsonElement>(nameof(ICaseEventsClient.ReceiveCaseEvent), caseEvent =>
        {
            events.Enqueue(caseEvent);

            string?[] types = [.. events.Select(e => e.GetProperty("type").GetString())];

            if (types.Contains(CaseEventTypes.AnalysisCompleted)
                && types.Contains(CaseEventTypes.EvidenceAnalyzed)
                && types.Count(type => type == CaseEventTypes.AgentProgress) == 2)
            {
                allArrived.TrySetResult();
            }
        });
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(CaseEventsHub.JoinCase), caseId);

        // Act
        Guid runId = await StartAnalysisAsync(owner, caseId);

        // Assert
        await allArrived.Task.WaitAsync(Timeout);

        JsonElement analyzed = events.Single(e => e.GetProperty("type").GetString() == CaseEventTypes.EvidenceAnalyzed);
        analyzed.GetProperty("payload").GetProperty("evidence_id").GetGuid().ShouldBe(invoiceId);

        JsonElement[] progress = [.. events
            .Where(e => e.GetProperty("type").GetString() == CaseEventTypes.AgentProgress)
            .Select(e => e.GetProperty("payload"))];
        progress.Select(p => p.GetProperty("step").GetString()).ShouldBe(["documents", "case"], ignoreOrder: true);
        progress.ShouldAllBe(p => p.GetProperty("run_id").GetGuid() == runId);
        JsonElement documents = progress.Single(p => p.GetProperty("step").GetString() == "documents");
        documents.GetProperty("done").GetInt32().ShouldBe(1);
        documents.GetProperty("total").GetInt32().ShouldBe(1);

        events.Single(e => e.GetProperty("type").GetString() == CaseEventTypes.AnalysisCompleted)
            .GetProperty("payload").GetProperty("run_id").GetGuid().ShouldBe(runId);
    }

    [Fact]
    public async Task Analyze_Should_FailTheRun_WhenTheEngineDoesNotAnswer_AndAllowANewOne()
    {
        // Arrange - no stub: the simulator answers 404, like an engine without the endpoint
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);

        // Act
        await StartAnalysisAsync(owner, caseId);

        // Assert
        JsonElement analyses = await WaitForRunAsync(owner, caseId, "failed");
        analyses.GetProperty("latest_run").GetProperty("failure_code").GetString().ShouldBe("Analyses.AiEngineUnavailable");
        analyses.GetProperty("items").GetArrayLength().ShouldBe(0);

        HttpResponseMessage again = await AnalyzeAsync(owner, caseId);
        again.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Analyze_Should_FailTheRun_WhenTheEngineRejectsTheRequest()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        Guid invoiceId = await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        await Factory.Engines.StubPostAsync(
            $"{EngineSimulator.AiEnginePath}/agents/investigator/run",
            new { Evidences = new[] { new { Id = invoiceId } } },
            HttpStatusCode.RequestEntityTooLarge);

        // Act
        await StartAnalysisAsync(owner, caseId);

        // Assert
        JsonElement analyses = await WaitForRunAsync(owner, caseId, "failed");
        analyses.GetProperty("latest_run").GetProperty("failure_code").GetString().ShouldBe("Analyses.Rejected");
    }

    [Fact]
    public async Task ProcessingANewEvidence_Should_MarkTheCaseAnalysesStale()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        Guid invoiceId = await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        await StubDocumentAnalysisAsync(invoiceId, "covers the engine for 12 months");
        await StubCaseAnalysisAsync(caseId, invoiceId, invoiceId);
        await StartAnalysisAsync(owner, caseId);
        await WaitForRunAsync(owner, caseId, "completed");

        // Act
        await ProcessedEvidenceAsync(owner, caseId, "chat.pdf", ChatText);

        // Assert
        await WaitForCaseAnalysesStaleAsync(owner, caseId);
    }

    [Fact]
    public async Task EditingTheDescription_Should_MarkTheCaseAnalysesStale()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        Guid invoiceId = await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        await StubDocumentAnalysisAsync(invoiceId, "covers the engine for 12 months");
        await StubCaseAnalysisAsync(caseId, invoiceId, invoiceId);
        await StartAnalysisAsync(owner, caseId);
        await WaitForRunAsync(owner, caseId, "completed");

        // Act
        HttpResponseMessage response = await owner.Client.PutAsJsonAsync(
            $"/api/cases/{caseId}", new { title = "Motorbike warranty", description = "The engine broke after one week." });

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await WaitForCaseAnalysesStaleAsync(owner, caseId);
    }

    [Fact]
    public async Task DeletingAnEvidence_Should_RemoveItsAnalysis_AndMarkTheCaseAnalysesStale()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        Guid invoiceId = await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        Guid chatId = await ProcessedEvidenceAsync(owner, caseId, "chat.pdf", ChatText);
        await StubDocumentAnalysisAsync(invoiceId, "covers the engine for 12 months");
        await StubDocumentAnalysisAsync(chatId, "does not cover the engine");
        await StubCaseAnalysisAsync(caseId, invoiceId, chatId);
        await StartAnalysisAsync(owner, caseId);
        await WaitForRunAsync(owner, caseId, "completed");

        // Act
        HttpResponseMessage response = await owner.Client.DeleteAsync(
            new Uri($"/api/cases/{caseId}/evidences/{chatId}", UriKind.Relative));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        JsonElement analyses = await WaitForCaseAnalysesStaleAsync(owner, caseId);
        Guid?[] documentEvidenceIds = [.. analyses.GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("scope").GetString() == "document")
            .Select(i => (Guid?)i.GetProperty("evidence_id").GetGuid())];
        documentEvidenceIds.ShouldBe([invoiceId]);
    }

    [Fact]
    public async Task Analyze_Should_Return400_WhenNoEvidenceIsProcessed()
    {
        // Arrange - uploaded but never extracted
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        await UploadPdfAsync(owner, caseId);

        // Act
        HttpResponseMessage response = await AnalyzeAsync(owner, caseId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Analyses.NoProcessedEvidence");
    }

    [Fact]
    public async Task Analyze_Should_Return409_WhileAnotherRunMoves()
    {
        // Arrange - a run that is still moving, written without its background work
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        await InsertRunAsync(caseId, "running", DateTime.UtcNow);

        // Act
        HttpResponseMessage response = await AnalyzeAsync(owner, caseId);

        // Assert
        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Analyses.AlreadyRunning");
    }

    [Fact]
    public async Task Analyze_Should_ReplaceARunThatStoppedMoving()
    {
        // Arrange - its background work died an hour ago
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);
        await ProcessedEvidenceAsync(owner, caseId, "invoice.pdf", InvoiceText);
        Guid stuckId = await InsertRunAsync(caseId, "running", DateTime.UtcNow.AddHours(-1));

        // Act
        HttpResponseMessage response = await AnalyzeAsync(owner, caseId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        RunRow stuck = await QueryDbAsync<AnalysesDbContext, RunRow>(db => db.Database
            .SqlQuery<RunRow>($"SELECT status::text AS status, failure_code FROM analyses.analysis_runs WHERE id = {stuckId}")
            .SingleAsync());
        stuck.ShouldBe(new RunRow("failed", "Analyses.Abandoned"));
    }

    [Fact]
    public async Task Analyses_Should_Return404_WhenTheUserCannotSeeTheCase()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        TestSession stranger = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);

        // Act
        HttpResponseMessage analyze = await AnalyzeAsync(stranger, caseId);
        HttpResponseMessage read = await stranger.Client.GetAsync(new Uri($"/api/cases/{caseId}/analyses", UriKind.Relative));

        // Assert
        await analyze.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
        await read.ShouldBeProblemAsync(HttpStatusCode.NotFound, "Cases.NotFound");
    }

    [Fact]
    public async Task Analyses_Should_Return401_WithoutASession()
    {
        // Arrange
        HttpClient anonymous = CreateClient();

        // Act
        HttpResponseMessage response = await anonymous.GetAsync(new Uri($"/api/cases/{Guid.NewGuid()}/analyses", UriKind.Relative));

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Analyses_Should_BeEmpty_BeforeTheFirstRun()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseWithDescriptionAsync(owner);

        // Act
        JsonElement analyses = await GetAnalysesAsync(owner, caseId);

        // Assert
        analyses.GetProperty("latest_run").ValueKind.ShouldBe(JsonValueKind.Null);
        analyses.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    // The case analyses all stale, and the document analyses already updated by the same handler.
    private static async Task<JsonElement> WaitForCaseAnalysesStaleAsync(TestSession user, Guid caseId)
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        while (true)
        {
            JsonElement analyses = await GetAnalysesAsync(user, caseId);
            JsonElement[] caseAnalyses = [.. analyses.GetProperty("items").EnumerateArray()
                .Where(i => i.GetProperty("scope").GetString() == "case")];
            caseAnalyses.ShouldNotBeEmpty();

            if (caseAnalyses.All(a => a.GetProperty("stale").GetBoolean()))
            {
                return analyses;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation.Token);
        }
    }

    private static async Task<Guid> CreateCaseWithDescriptionAsync(TestSession owner)
    {
        HttpResponseMessage response = await owner.Client.PostAsJsonAsync(
            "/api/cases", new { title = "Motorbike warranty", description = Description });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> AnalyzeAsync(TestSession user, Guid caseId) =>
        user.Client.PostAsync(new Uri($"/api/cases/{caseId}/analyze", UriKind.Relative), content: null);

    private static async Task<Guid> StartAnalysisAsync(TestSession user, Guid caseId)
    {
        HttpResponseMessage response = await AnalyzeAsync(user, caseId);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static Task<JsonElement> GetAnalysesAsync(TestSession user, Guid caseId) =>
        user.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/analyses");

    private static async Task<JsonElement> WaitForRunAsync(TestSession user, Guid caseId, string status)
    {
        using var cancellation = new CancellationTokenSource(Timeout);

        while (true)
        {
            JsonElement analyses = await GetAnalysesAsync(user, caseId);
            JsonElement run = analyses.GetProperty("latest_run");

            if (run.ValueKind is JsonValueKind.Object && run.GetProperty("status").GetString() == status)
            {
                return analyses;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation.Token);
        }
    }

    // Uploaded, read by the simulated document-engine (one page) and processed.
    private async Task<Guid> ProcessedEvidenceAsync(TestSession owner, Guid caseId, string fileName, string pageText)
    {
        Guid evidenceId = await UploadPdfAsync(owner, caseId, fileName);
        await Factory.Engines.StubPostAsync(
            $"{EngineSimulator.DocumentEnginePath}/extract",
            new { EvidenceId = evidenceId },
            HttpStatusCode.OK,
            new { Pages = new[] { new { Number = 1, Text = pageText } } });

        HttpResponseMessage extract = await owner.Client.PostAsync(
            new Uri($"/api/cases/{caseId}/evidences/{evidenceId}/extract", UriKind.Relative), content: null);
        extract.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        using var cancellation = new CancellationTokenSource(Timeout);

        while ((await owner.Client.GetFromJsonAsync<JsonElement>($"/api/cases/{caseId}/evidences/{evidenceId}"))
               .GetProperty("status").GetString() != "processed")
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation.Token);
        }

        return evidenceId;
    }

    // The investigator's answer for one evidence: one finding quoted from the page, one with a
    // quote that is nowhere (dropped by CitationVerifier), and a gap.
    private Task StubDocumentAnalysisAsync(Guid evidenceId, string quote) =>
        Factory.Engines.StubPostAsync(
            $"{EngineSimulator.AiEnginePath}/agents/investigator/run",
            new { Scope = "document", Evidences = new[] { new { Id = evidenceId, Status = "processed" } } },
            HttpStatusCode.OK,
            new
            {
                Agent = "investigator",
                Summary = "What the document shows.",
                Confidence = 0.8,
                Findings = new object[]
                {
                    new
                    {
                        Title = "Warranty",
                        Severity = "high",
                        Citations = new[] { new { Source = "evidence", EvidenceId = evidenceId, Page = 1, Quote = quote } },
                    },
                    new
                    {
                        Title = "Invented",
                        Severity = "low",
                        Citations = new[] { new { Source = "evidence", EvidenceId = evidenceId, Page = 1, Quote = "a sentence nobody wrote" } },
                    },
                },
                Gaps = new[] { new { Title = "No written complaint" } },
            });

    // The case workflow: the investigator finds the contradiction between both documents, the
    // contractual agent dates the breakdown from the description.
    private Task StubCaseAnalysisAsync(Guid caseId, Guid invoiceId, Guid chatId) =>
        Factory.Engines.StubPostAsync(
            $"{EngineSimulator.AiEnginePath}/workflows/case-analysis",
            new { Scope = "case", Case = new { Id = caseId, Description } },
            HttpStatusCode.OK,
            new object[]
            {
                new
                {
                    Agent = "investigator",
                    Summary = "The seller contradicts the invoice.",
                    Contradictions = new[]
                    {
                        new
                        {
                            StatementA = "The warranty covers the engine.",
                            StatementB = "The seller says it does not.",
                            Citations = new[]
                            {
                                new { Source = "evidence", EvidenceId = invoiceId, Page = 1, Quote = "covers the engine" },
                                new { Source = "evidence", EvidenceId = chatId, Page = 1, Quote = chatId == invoiceId ? "warranty covers" : "does not cover the engine" },
                            },
                        },
                    },
                },
                new
                {
                    Agent = "contractual",
                    Timeline = new[]
                    {
                        new
                        {
                            Timestamp = "2026-11-01T00:00:00Z",
                            Description = "The engine breaks down",
                            Citations = new object[]
                            {
                                new { Source = "description", Quote = "The engine broke down two weeks" },
                                new { Source = "description", Quote = "a quote that is not in the description" },
                            },
                        },
                    },
                },
            });

    private async Task<Guid> InsertRunAsync(Guid caseId, string status, DateTime updatedAt)
    {
        var runId = Guid.CreateVersion7();

        await QueryDbAsync<AnalysesDbContext, int>(db => db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO analyses.analysis_runs
                 (id, case_id, requested_by, status, step, documents_analyzed, documents_total, created_at, updated_at)
             VALUES
                 ({runId}, {caseId}, {Guid.NewGuid()}, {status}::analyses.analysis_run_status, 'documents', 0, 0, {updatedAt}, {updatedAt})
             """));

        return runId;
    }

    private sealed record RunRow(string Status, string? FailureCode);
}

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Analyses.Infrastructure.AiEngine;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;
using Microsoft.Extensions.Logging.Abstractions;

namespace Evidentia.Modules.Analyses.UnitTests.AiEngine;

public sealed class AiEngineClientTests
{
    private readonly Guid _caseId = Guid.NewGuid();
    private readonly CaseSnapshot _case;
    private readonly ProcessedEvidence _evidence;

    public AiEngineClientTests()
    {
        _case = TestData.Case(_caseId);
        _evidence = TestData.Evidence(_caseId);
    }

    [Fact]
    public async Task AnalyzeDocumentAsync_Should_SendTheContractBody_AndMapTheAnswer()
    {
        // Arrange
        var stub = new StubHandler(_ => Json(HttpStatusCode.OK, $$"""
            {
              "agent": "investigator",
              "summary": "  The engine failed early.  ",
              "confidence": 0.9,
              "findings": [
                { "title": "Warranty", "severity": "high",
                  "citations": [{ "source": "evidence", "evidence_id": "{{_evidence.Id}}", "page": "1", "quote": "covers the engine" }] }
              ],
              "timeline": [{ "timestamp": "2026-01-10T00:00:00Z", "description": "Bought", "citations": [] }],
              "gaps": [{ "title": "No written complaint" }]
            }
            """));
        AiEngineClient client = Client(stub);

        // Act
        Result<AgentReport> result = await client.AnalyzeDocumentAsync(_case, _evidence);

        // Assert
        stub.LastRequest!.RequestUri!.AbsolutePath.ShouldBe("/ai-engine/agents/investigator/run");
        JsonNode body = JsonNode.Parse(stub.LastBody!)!;
        body["scope"]!.GetValue<string>().ShouldBe("document");
        body["case"]!["id"]!.GetValue<Guid>().ShouldBe(_caseId);
        body["case"]!["description"]!.GetValue<string>().ShouldBe(_case.Description);
        body["evidences"]!.AsArray().ShouldHaveSingleItem();
        body["evidences"]![0]!["status"]!.GetValue<string>().ShouldBe("processed");
        body["evidences"]![0]!["file_name"]!.GetValue<string>().ShouldBe("invoice.pdf");
        body["evidences"]![0]!["pages"]![0]!["text"]!.GetValue<string>().ShouldBe(TestData.PageText);

        AgentReport report = result.Value;
        report.Agent.ShouldBe(AnalysisAgent.Investigator);
        report.Summary.ShouldBe("The engine failed early.");
        report.Confidence.ShouldBe(0.9);
        report.Findings.ShouldHaveSingleItem().Citations.ShouldHaveSingleItem()
            .ShouldBe(new Citation(CitationSource.Evidence, _evidence.Id, 1, "covers the engine"));
        report.Timeline.ShouldHaveSingleItem().Timestamp.ShouldBe(new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero));
        report.Gaps.ShouldHaveSingleItem().Severity.ShouldBeNull();
    }

    [Fact]
    public async Task AnalyzeDocumentAsync_Should_DropMalformedItems_InsteadOfFailing()
    {
        // Arrange
        var stub = new StubHandler(_ => Json(HttpStatusCode.OK, $$"""
            {
              "confidence": 7,
              "findings": [
                { "title": "No severity" },
                { "title": "Critical?", "severity": "critical" },
                { "title": "  ", "severity": "low" },
                null,
                { "title": "Kept", "severity": "medium", "citations": [
                    { "source": "evidence", "quote": "no evidence id" },
                    { "source": "evidence", "evidence_id": "not-a-guid", "page": 1, "quote": "bad id" },
                    { "source": "description", "evidence_id": "{{_evidence.Id}}", "page": 4, "quote": "broke after" },
                    { "source": "rumor", "quote": "unknown source" }
                ] }
              ],
              "contradictions": [{ "statement_a": "Only one side" }],
              "timeline": [{ "timestamp": "last summer", "description": "Vague" }],
              "gaps": [{ "title": "Receipt", "severity": "urgent" }]
            }
            """));

        // Act
        Result<AgentReport> result = await Client(stub).AnalyzeDocumentAsync(_case, _evidence);

        // Assert
        AgentReport report = result.Value;
        report.Agent.ShouldBe(AnalysisAgent.Investigator);
        report.Confidence.ShouldBeNull();
        Finding finding = report.Findings.ShouldHaveSingleItem();
        finding.Title.ShouldBe("Kept");
        finding.Citations.ShouldHaveSingleItem().ShouldBe(new Citation(CitationSource.Description, null, null, "broke after"));
        report.Contradictions.ShouldBeEmpty();
        report.Timeline.ShouldBeEmpty();
        report.Gaps.ShouldHaveSingleItem().Severity.ShouldBeNull();
    }

    [Fact]
    public async Task AnalyzeCaseAsync_Should_KeepOneReportPerKnownAgent()
    {
        // Arrange
        var stub = new StubHandler(_ => Json(HttpStatusCode.OK, """
            [
              { "agent": "investigator", "summary": "A" },
              { "agent": "contractual", "summary": "B" },
              { "agent": "astrologer", "summary": "C" },
              { "summary": "no agent" }
            ]
            """));

        // Act
        Result<IReadOnlyList<AgentReport>> result = await Client(stub).AnalyzeCaseAsync(_case, [_evidence, TestData.Evidence(_caseId)]);

        // Assert
        stub.LastRequest!.RequestUri!.AbsolutePath.ShouldBe("/ai-engine/workflows/case-analysis");
        JsonNode body = JsonNode.Parse(stub.LastBody!)!;
        body["scope"]!.GetValue<string>().ShouldBe("case");
        body["evidences"]!.AsArray().Count.ShouldBe(2);
        result.Value.Select(r => r.Agent).ShouldBe([AnalysisAgent.Investigator, AnalysisAgent.Contractual]);
    }

    [Fact]
    public async Task AnalyzeCaseAsync_Should_ReturnUnavailable_WhenNoAnalysisIsUsable()
    {
        // Arrange
        var stub = new StubHandler(_ => Json(HttpStatusCode.OK, """[{ "agent": "astrologer" }]"""));

        // Act
        Result<IReadOnlyList<AgentReport>> result = await Client(stub).AnalyzeCaseAsync(_case, [_evidence]);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.AiEngineUnavailable);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task AnalyzeDocumentAsync_Should_ReturnRejected_WhenTheEngineRefusesTheRequest(HttpStatusCode status)
    {
        // Arrange
        var stub = new StubHandler(_ => new HttpResponseMessage(status));

        // Act
        Result<AgentReport> result = await Client(stub).AnalyzeDocumentAsync(_case, _evidence);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.Rejected);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task AnalyzeDocumentAsync_Should_ReturnUnavailable_WhenTheEngineFails(HttpStatusCode status)
    {
        // Arrange
        var stub = new StubHandler(_ => new HttpResponseMessage(status));

        // Act
        Result<AgentReport> result = await Client(stub).AnalyzeDocumentAsync(_case, _evidence);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.AiEngineUnavailable);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{ "findings": "not a list" }""")]
    public async Task AnalyzeDocumentAsync_Should_ReturnUnavailable_WhenTheAnswerIsNotAnAnalysis(string answer)
    {
        // Arrange
        var stub = new StubHandler(_ => Json(HttpStatusCode.OK, answer));

        // Act
        Result<AgentReport> result = await Client(stub).AnalyzeDocumentAsync(_case, _evidence);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.AiEngineUnavailable);
    }

    [Fact]
    public async Task AnalyzeDocumentAsync_Should_ReturnUnavailable_WhenTheNetworkFails()
    {
        // Arrange
        var stub = new StubHandler(_ => throw new HttpRequestException("connection refused"));

        // Act
        Result<AgentReport> result = await Client(stub).AnalyzeDocumentAsync(_case, _evidence);

        // Assert
        result.Error.ShouldBe(AnalysisRunErrors.AiEngineUnavailable);
    }

    [Fact]
    public async Task AnalyzeDocumentAsync_Should_PropagateTheCallersCancellation()
    {
        // Arrange
        var stub = new StubHandler(_ => Json(HttpStatusCode.OK, "{}"));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act & Assert
        await Should.ThrowAsync<OperationCanceledException>(
            () => Client(stub).AnalyzeDocumentAsync(_case, _evidence, cancellation.Token));
    }

    private static AiEngineClient Client(StubHandler stub) =>
        new(new HttpClient(stub) { BaseAddress = new Uri("http://ai-engine.test/ai-engine/") }, NullLogger<AiEngineClient>.Instance);

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);

            return respond(request);
        }
    }
}

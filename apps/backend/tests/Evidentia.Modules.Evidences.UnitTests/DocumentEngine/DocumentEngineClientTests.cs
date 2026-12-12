using System.Net;
using System.Text;
using System.Text.Json;
using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.DocumentEngine;
using Microsoft.Extensions.Logging.Abstractions;
using Polly.Timeout;

namespace Evidentia.Modules.Evidences.UnitTests.DocumentEngine;

public sealed class DocumentEngineClientTests
{
    private static readonly DocumentExtractionRequest Request = new(
        Guid.Parse("0193f000-0000-7000-8000-000000000001"),
        Guid.Parse("0193f000-0000-7000-8000-000000000002"),
        "cases/0193f000-0000-7000-8000-000000000002/evidences/0193f000-0000-7000-8000-000000000001.pdf",
        EvidenceType.Pdf,
        "application/pdf");

    [Fact]
    public async Task ExtractAsync_Should_PostTheRequestInSnakeCase_AndReturnThePages()
    {
        // Arrange
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, """
            { "pages": [ { "number": 1, "text": "Invoice" }, { "number": 2, "text": null } ], "metadata": {} }
            """));

        // Act
        Result<DocumentExtraction> result = await ClientWith(handler).ExtractAsync(Request);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.Pages.ShouldBe([new ExtractedPage(1, "Invoice"), new ExtractedPage(2, string.Empty)]);

        handler.LastRequest!.Method.ShouldBe(HttpMethod.Post);
        handler.LastRequest.RequestUri!.AbsoluteUri.ShouldBe("http://document-engine.test/extract");

        using JsonDocument body = JsonDocument.Parse(handler.LastBody!);
        body.RootElement.GetProperty("evidence_id").GetGuid().ShouldBe(Request.EvidenceId);
        body.RootElement.GetProperty("case_id").GetGuid().ShouldBe(Request.CaseId);
        body.RootElement.GetProperty("storage_path").GetString().ShouldBe(Request.StoragePath);
        body.RootElement.GetProperty("type").GetString().ShouldBe("pdf");
        body.RootElement.GetProperty("content_type").GetString().ShouldBe("application/pdf");
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public async Task ExtractAsync_Should_ReturnExtractionFailed_WhenTheEngineCannotReadTheFile(HttpStatusCode status)
    {
        // Arrange
        var handler = new StubHandler(_ => Json(status, """{ "detail": "encrypted pdf" }"""));

        // Act
        Result<DocumentExtraction> result = await ClientWith(handler).ExtractAsync(Request);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.ExtractionFailed);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task ExtractAsync_Should_ReturnUnavailable_WhenTheEngineFails(HttpStatusCode status)
    {
        // Arrange
        var handler = new StubHandler(_ => Json(status, "{}"));

        // Act
        Result<DocumentExtraction> result = await ClientWith(handler).ExtractAsync(Request);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.DocumentEngineUnavailable);
    }

    [Theory]
    [InlineData("""{ "metadata": {} }""")]
    [InlineData("""{ "pages": [ { "number": 0, "text": "x" } ] }""")]
    [InlineData("""{ "pages": [ { "number": 1, "text": "a" }, { "number": 1, "text": "b" } ] }""")]
    [InlineData("""{ "pages": [ null ] }""")]
    [InlineData("not json")]
    public async Task ExtractAsync_Should_ReturnUnavailable_WhenTheResponseIsInvalid(string body)
    {
        // Arrange
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, body));

        // Act
        Result<DocumentExtraction> result = await ClientWith(handler).ExtractAsync(Request);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.DocumentEngineUnavailable);
    }

    [Fact]
    public async Task ExtractAsync_Should_ReturnUnavailable_WhenTheEngineIsUnreachable()
    {
        // Arrange
        var handler = new StubHandler(_ => throw new HttpRequestException("connection refused"));

        // Act
        Result<DocumentExtraction> result = await ClientWith(handler).ExtractAsync(Request);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.DocumentEngineUnavailable);
    }

    [Fact]
    public async Task ExtractAsync_Should_ReturnUnavailable_WhenTheResiliencePipelineGivesUp()
    {
        // Arrange - what the standard resilience handler throws once the attempts time out
        var handler = new StubHandler(_ => throw new TimeoutRejectedException());

        // Act
        Result<DocumentExtraction> result = await ClientWith(handler).ExtractAsync(Request);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.DocumentEngineUnavailable);
    }

    [Fact]
    public async Task ExtractAsync_Should_LetTheCallerCancel()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var handler = new StubHandler(_ => Json(HttpStatusCode.OK, """{ "pages": [] }"""));

        // Act
        Func<Task> act = () => ClientWith(handler).ExtractAsync(Request, cancellation.Token);

        // Assert
        await act.ShouldThrowAsync<OperationCanceledException>();
    }

    private static DocumentEngineClient ClientWith(StubHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://document-engine.test/") },
            NullLogger<DocumentEngineClient>.Instance);

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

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

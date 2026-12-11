using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Serialization;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Microsoft.Extensions.Logging;
using Polly;

namespace Evidentia.Modules.Evidences.Infrastructure.DocumentEngine;

// Typed client of POST {Evidences:DocumentEngine:BaseUrl}/extract (extraction.schema.json, proposed
// in docs/cambios-fuera-del-backend). The resilience pipeline (EvidencesModule) already retries
// transient errors, so whatever reaches this code is final for this run. Never logs file names or
// extracted text: they may hold personal data.
internal sealed partial class DocumentEngineClient(HttpClient httpClient, ILogger<DocumentEngineClient> logger)
    : IDocumentEngineClient
{
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public async Task<Result<DocumentExtraction>> ExtractAsync(
        DocumentExtractionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var body = new ExtractRequest(
            request.EvidenceId,
            request.CaseId,
            request.StoragePath,
            request.Type,
            request.ContentType);

        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync("extract", body, JsonOptions, cancellationToken);

            if (IsUnreadableFile(response.StatusCode))
            {
                LogUnreadableFile(logger, request.EvidenceId, (int)response.StatusCode);
                return Result.Failure<DocumentExtraction>(EvidenceErrors.ExtractionFailed);
            }

            if (!response.IsSuccessStatusCode)
            {
                LogEngineStatus(logger, request.EvidenceId, (int)response.StatusCode);
                return Result.Failure<DocumentExtraction>(EvidenceErrors.DocumentEngineUnavailable);
            }

            ExtractResponse? extraction = await response.Content.ReadFromJsonAsync<ExtractResponse>(JsonOptions, cancellationToken);

            if (!TryReadPages(extraction, out List<ExtractedPage> pages))
            {
                LogInvalidResponse(logger, request.EvidenceId);
                return Result.Failure<DocumentExtraction>(EvidenceErrors.DocumentEngineUnavailable);
            }

            return new DocumentExtraction(pages);
        }
        catch (HttpRequestException exception)
        {
            return Unavailable(exception, request.EvidenceId);
        }
        catch (ExecutionRejectedException exception)
        {
            // Polly: the attempt or the whole request timed out, or the circuit is open.
            return Unavailable(exception, request.EvidenceId);
        }
        catch (JsonException exception)
        {
            return Unavailable(exception, request.EvidenceId);
        }
    }

    // The engine read the request and says the file itself can't be processed: retrying won't help.
    private static bool IsUnreadableFile(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.BadRequest
            or HttpStatusCode.RequestEntityTooLarge
            or HttpStatusCode.UnsupportedMediaType
            or HttpStatusCode.UnprocessableEntity;

    // Page numbers start at 1 and are unique: they are what citations point to.
    private static bool TryReadPages(ExtractResponse? extraction, out List<ExtractedPage> pages)
    {
        pages = [];

        if (extraction?.Pages is null)
        {
            return false;
        }

        var numbers = new HashSet<int>();

        foreach (ExtractedPageDto? page in extraction.Pages)
        {
            if (page is null || page.Number < 1 || !numbers.Add(page.Number))
            {
                return false;
            }

            pages.Add(new ExtractedPage(page.Number, page.Text ?? string.Empty));
        }

        return true;
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonDefaults.Configure(options);

        return options;
    }

    private Result<DocumentExtraction> Unavailable(Exception exception, Guid evidenceId)
    {
        LogEngineError(logger, exception, evidenceId);

        return Result.Failure<DocumentExtraction>(EvidenceErrors.DocumentEngineUnavailable);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Document engine could not read evidence {EvidenceId}: HTTP {StatusCode}")]
    private static partial void LogUnreadableFile(ILogger logger, Guid evidenceId, int statusCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Document engine answered HTTP {StatusCode} for evidence {EvidenceId}")]
    private static partial void LogEngineStatus(ILogger logger, Guid evidenceId, int statusCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "Document engine returned invalid pages for evidence {EvidenceId}")]
    private static partial void LogInvalidResponse(ILogger logger, Guid evidenceId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Document engine call failed for evidence {EvidenceId}")]
    private static partial void LogEngineError(ILogger logger, Exception exception, Guid evidenceId);

    // snake_case on the wire, like every contract.
    private sealed record ExtractRequest(Guid EvidenceId, Guid CaseId, string StoragePath, EvidenceType Type, string ContentType);

    private sealed record ExtractResponse(IReadOnlyList<ExtractedPageDto?>? Pages);

    private sealed record ExtractedPageDto(int Number, string? Text);
}

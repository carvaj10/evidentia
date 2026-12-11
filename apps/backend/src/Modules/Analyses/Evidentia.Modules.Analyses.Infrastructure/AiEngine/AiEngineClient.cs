using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Serialization;
using Evidentia.Modules.Analyses.Application.Abstractions.AiEngine;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;
using Microsoft.Extensions.Logging;
using Polly;

namespace Evidentia.Modules.Analyses.Infrastructure.AiEngine;

// Typed client of the ai-engine (analysis-request.schema.json, proposed in
// docs/cambios-fuera-del-backend). The resilience pipeline (AnalysesModule) already retried
// transient errors, so whatever reaches this code is final for this step. Never logs the case's
// description, the evidences' text or what the agents wrote: they may hold personal data.
internal sealed partial class AiEngineClient(HttpClient httpClient, ILogger<AiEngineClient> logger) : IAiEngineClient
{
    private const string DocumentScope = "document";
    private const string CaseScope = "case";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public async Task<Result<AgentReport>> AnalyzeDocumentAsync(
        CaseSnapshot @case,
        ProcessedEvidence evidence,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(@case);
        ArgumentNullException.ThrowIfNull(evidence);

        Result<AnalysisDto> response = await PostAsync<AnalysisDto>(
            "agents/investigator/run",
            Request(DocumentScope, @case, [evidence]),
            @case.Id,
            cancellationToken);

        if (response.IsFailure)
        {
            return Result.Failure<AgentReport>(response.Error);
        }

        AgentReport? report = AgentReportMapper.Map(response.Value, AnalysisAgent.Investigator);

        if (report is null)
        {
            LogInvalidResponse(logger, @case.Id);
            return Result.Failure<AgentReport>(AnalysisRunErrors.AiEngineUnavailable);
        }

        return report;
    }

    public async Task<Result<IReadOnlyList<AgentReport>>> AnalyzeCaseAsync(
        CaseSnapshot @case,
        IReadOnlyList<ProcessedEvidence> evidences,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(@case);
        ArgumentNullException.ThrowIfNull(evidences);

        Result<List<AnalysisDto?>> response = await PostAsync<List<AnalysisDto?>>(
            "workflows/case-analysis",
            Request(CaseScope, @case, evidences),
            @case.Id,
            cancellationToken);

        if (response.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AgentReport>>(response.Error);
        }

        // An item without a known agent is dropped; an answer with none left is not an analysis.
        List<AgentReport> reports = [.. response.Value.Select(dto => AgentReportMapper.Map(dto)).OfType<AgentReport>()];

        if (reports.Count == 0)
        {
            LogInvalidResponse(logger, @case.Id);
            return Result.Failure<IReadOnlyList<AgentReport>>(AnalysisRunErrors.AiEngineUnavailable);
        }

        return reports;
    }

    private static AnalysisRequestDto Request(string scope, CaseSnapshot @case, IReadOnlyList<ProcessedEvidence> evidences) =>
        new(
            scope,
            new CaseDto(@case.Id, @case.Title, @case.Description, @case.Status, @case.CreatedAt, @case.UpdatedAt),
            [.. evidences.Select(evidence => new EvidenceDto(
                evidence.Id,
                evidence.CaseId,
                evidence.Type,
                evidence.FileName,
                evidence.Sha256,
                "processed",
                [.. evidence.Pages.Select(page => new PageDto(page.Number, page.Text))]))]);

    // The engine read the request and refuses it (too large, unusable): retrying won't help.
    private static bool IsRejected(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.BadRequest
            or HttpStatusCode.RequestEntityTooLarge
            or HttpStatusCode.UnprocessableEntity;

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonDefaults.Configure(options);

        // Models sometimes quote numbers ("page": "3").
        options.NumberHandling = JsonNumberHandling.AllowReadingFromString;

        return options;
    }

    private async Task<Result<TResponse>> PostAsync<TResponse>(
        string path,
        AnalysisRequestDto body,
        Guid caseId,
        CancellationToken cancellationToken)
        where TResponse : class
    {
        try
        {
            using HttpResponseMessage response = await httpClient.PostAsJsonAsync(path, body, JsonOptions, cancellationToken);

            if (IsRejected(response.StatusCode))
            {
                LogRejected(logger, caseId, body.Scope, (int)response.StatusCode);
                return Result.Failure<TResponse>(AnalysisRunErrors.Rejected);
            }

            if (!response.IsSuccessStatusCode)
            {
                LogEngineStatus(logger, caseId, body.Scope, (int)response.StatusCode);
                return Result.Failure<TResponse>(AnalysisRunErrors.AiEngineUnavailable);
            }

            TResponse? content = await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken);

            if (content is null)
            {
                LogInvalidResponse(logger, caseId);
                return Result.Failure<TResponse>(AnalysisRunErrors.AiEngineUnavailable);
            }

            return content;
        }
        catch (HttpRequestException exception)
        {
            return Unavailable<TResponse>(exception, caseId, body.Scope);
        }
        catch (ExecutionRejectedException exception)
        {
            // Polly: the attempt or the whole request timed out, or the circuit is open.
            return Unavailable<TResponse>(exception, caseId, body.Scope);
        }
        catch (JsonException exception)
        {
            return Unavailable<TResponse>(exception, caseId, body.Scope);
        }
    }

    private Result<TResponse> Unavailable<TResponse>(Exception exception, Guid caseId, string scope)
    {
        LogEngineError(logger, exception, caseId, scope);

        return Result.Failure<TResponse>(AnalysisRunErrors.AiEngineUnavailable);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI engine rejected the {Scope} analysis of case {CaseId}: HTTP {StatusCode}")]
    private static partial void LogRejected(ILogger logger, Guid caseId, string scope, int statusCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "AI engine answered HTTP {StatusCode} to the {Scope} analysis of case {CaseId}")]
    private static partial void LogEngineStatus(ILogger logger, Guid caseId, string scope, int statusCode);

    [LoggerMessage(Level = LogLevel.Error, Message = "AI engine returned no usable analysis for case {CaseId}")]
    private static partial void LogInvalidResponse(ILogger logger, Guid caseId);

    [LoggerMessage(Level = LogLevel.Error, Message = "AI engine call failed for the {Scope} analysis of case {CaseId}")]
    private static partial void LogEngineError(ILogger logger, Exception exception, Guid caseId, string scope);
}

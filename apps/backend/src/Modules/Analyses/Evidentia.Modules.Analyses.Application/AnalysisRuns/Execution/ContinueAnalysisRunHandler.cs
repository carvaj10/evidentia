using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Modules.Analyses.Application.Abstractions.AiEngine;
using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Cases.PublicApi;
using Evidentia.Modules.Evidences.PublicApi;
using Microsoft.Extensions.Logging;

namespace Evidentia.Modules.Analyses.Application.AnalysisRuns.Execution;

// Each message does one step: the oldest processed evidence without a document analysis (and
// queues the next message), or, once every evidence has one, the whole case (and completes).
// Every step is committed before the next starts: a redelivered message, or a later run, skips
// what is already analyzed. Engine failures end the run as failed; unexpected exceptions go
// to Wolverine's retries, and a run that stops moving is abandoned (AnalysisRun.AbandonedAfter).
public sealed partial class ContinueAnalysisRunHandler(
    IAnalysisRunRepository runRepository,
    IAnalysisRepository analysisRepository,
    IAnalysesUnitOfWork unitOfWork,
    ICasesApi casesApi,
    IEvidencesApi evidencesApi,
    IAiEngineClient aiEngineClient,
    IMessageScheduler messageScheduler,
    ILogger<ContinueAnalysisRunHandler> logger)
{
    public async Task Handle(ContinueAnalysisRun message, CancellationToken cancellationToken)
    {
        AnalysisRun? run = await runRepository.GetAsync(message.RunId, cancellationToken);

        if (run is null)
        {
            LogRunNotFound(logger, message.RunId);
            return;
        }

        if (run.Start().IsFailure)
        {
            LogRunFinished(logger, run.Id, run.Status);
            return;
        }

        CaseSnapshot? @case = await casesApi.GetAsync(run.CaseId, cancellationToken);
        IReadOnlyList<ProcessedEvidence> evidences = await evidencesApi.GetProcessedAsync(run.CaseId, cancellationToken);

        if (@case is null || evidences.Count == 0)
        {
            Error reason = @case is null ? AnalysisRunErrors.CaseNotFound(run.CaseId) : AnalysisRunErrors.NoProcessedEvidence;
            await FailAsync(run, reason, cancellationToken);
            return;
        }

        // Shows the run as running while the engine works.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        IReadOnlyCollection<Guid> analyzed = await analysisRepository.GetAnalyzedEvidenceIdsAsync(run.CaseId, cancellationToken);
        ProcessedEvidence? next = evidences.FirstOrDefault(evidence => !analyzed.Contains(evidence.Id));

        if (next is not null)
        {
            int done = evidences.Count(evidence => analyzed.Contains(evidence.Id)) + 1;
            await AnalyzeDocumentAsync(run, @case, next, done, evidences.Count, cancellationToken);
        }
        else
        {
            await AnalyzeCaseAsync(run, @case, evidences, cancellationToken);
        }
    }

    private async Task AnalyzeDocumentAsync(
        AnalysisRun run,
        CaseSnapshot @case,
        ProcessedEvidence evidence,
        int done,
        int total,
        CancellationToken cancellationToken)
    {
        Result<AgentReport> report = await aiEngineClient.AnalyzeDocumentAsync(@case, evidence, cancellationToken);

        if (report.IsFailure)
        {
            await FailAsync(run, report.Error, cancellationToken);
            return;
        }

        VerifiedReport verified = Verify(run, report.Value, @case, [evidence]);
        analysisRepository.Insert(Analysis.ForDocument(run.CaseId, run.Id, evidence.Id, verified));
        EnsureSuccess(run.RecordDocumentsAnalyzed(done, total));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // After the commit: a crash in between leaves the run still, and AbandonedAfter frees it.
        await messageScheduler.EnqueueAsync(new ContinueAnalysisRun(run.Id), cancellationToken);
    }

    private async Task AnalyzeCaseAsync(
        AnalysisRun run,
        CaseSnapshot @case,
        IReadOnlyList<ProcessedEvidence> evidences,
        CancellationToken cancellationToken)
    {
        EnsureSuccess(run.StartCaseStep());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        Result<IReadOnlyList<AgentReport>> reports = await aiEngineClient.AnalyzeCaseAsync(@case, evidences, cancellationToken);

        if (reports.IsFailure)
        {
            await FailAsync(run, reports.Error, cancellationToken);
            return;
        }

        // One analysis per agent (a unique index holds it): a repeated agent keeps its first report.
        foreach (AgentReport report in reports.Value.DistinctBy(report => report.Agent))
        {
            VerifiedReport verified = Verify(run, report, @case, evidences);
            analysisRepository.Insert(Analysis.ForCase(run.CaseId, run.Id, verified));
        }

        EnsureSuccess(run.Complete());

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private VerifiedReport Verify(
        AnalysisRun run,
        AgentReport report,
        CaseSnapshot @case,
        IReadOnlyList<ProcessedEvidence> evidences)
    {
        var sources = new CitationSources(
            @case.Description,
            evidences.SelectMany(evidence => evidence.Pages.Select(page => new CitedPage(evidence.Id, page.Number, page.Text))));

        VerifiedReport verified = CitationVerifier.Verify(report, sources);

        if (verified.DiscardedCitations > 0 || verified.DiscardedItems > 0)
        {
            LogCitationsDiscarded(logger, run.Id, report.Agent, verified.DiscardedCitations, verified.DiscardedItems);
        }

        return verified;
    }

    private async Task FailAsync(AnalysisRun run, Error reason, CancellationToken cancellationToken)
    {
        LogRunFailed(logger, run.Id, reason.Code);
        EnsureSuccess(run.Fail(reason));

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    // The run was started above: a refused transition here is a bug, not a retryable error.
    private static void EnsureSuccess(Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Unexpected analysis run transition: {result.Error.ToDebugString()}");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Analysis run {RunId} not found")]
    private static partial void LogRunNotFound(ILogger logger, Guid runId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Analysis run {RunId} is already {Status}")]
    private static partial void LogRunFinished(ILogger logger, Guid runId, AnalysisRunStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Analysis run {RunId} failed: {ErrorCode}")]
    private static partial void LogRunFailed(ILogger logger, Guid runId, string errorCode);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Analysis run {RunId}, agent {Agent}: {DiscardedCitations} citations not found in the text, {DiscardedItems} statements dropped")]
    private static partial void LogCitationsDiscarded(
        ILogger logger,
        Guid runId,
        AnalysisAgent agent,
        int discardedCitations,
        int discardedItems);
}

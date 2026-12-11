using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Application.Abstractions.Data;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Microsoft.Extensions.Logging;

namespace Evidentia.Modules.Evidences.Application.Evidences.Extraction;

// Runs on Wolverine's durable queue, outside any request: the engine may take minutes. A message
// delivered again (a restart in the middle) extracts again; a finished evidence is left alone.
// The engine's failures end in "failed" with their code, never in a retry loop: the client already
// retried, and a person can ask again (POST .../extract).
public sealed partial class ExtractEvidenceHandler(
    IEvidenceRepository evidenceRepository,
    IEvidencesUnitOfWork unitOfWork,
    IDocumentEngineClient documentEngineClient,
    ILogger<ExtractEvidenceHandler> logger)
{
    public async Task Handle(ExtractEvidence message, CancellationToken cancellationToken)
    {
        Evidence? evidence = await evidenceRepository.GetAsync(message.EvidenceId, cancellationToken);

        if (evidence is null)
        {
            LogEvidenceNotFound(logger, message.EvidenceId);
            return;
        }

        if (evidence.StartProcessing().IsFailure)
        {
            LogAlreadyFinished(logger, evidence.Id, evidence.Status);
            return;
        }

        // Saved before calling the engine, so the case shows "processing" meanwhile.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        Result<DocumentExtraction> extraction = await documentEngineClient.ExtractAsync(
            new DocumentExtractionRequest(evidence.Id, evidence.CaseId, evidence.StoragePath, evidence.Type, evidence.ContentType),
            cancellationToken);

        Result completed;

        if (extraction.IsSuccess)
        {
            completed = evidence.MarkProcessed([.. extraction.Value.Pages.Select(page => EvidencePage.Create(page.Number, page.Text))]);
        }
        else
        {
            LogExtractionFailed(logger, evidence.Id, extraction.Error.Code);
            completed = evidence.MarkFailed(extraction.Error);
        }

        // The evidence was set to processing above: finishing it can only fail through a bug.
        if (completed.IsFailure)
        {
            throw new InvalidOperationException($"Could not finish the extraction: {completed.Error.ToDebugString()}");
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Evidence {EvidenceId} to extract does not exist")]
    private static partial void LogEvidenceNotFound(ILogger logger, Guid evidenceId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Evidence {EvidenceId} is {Status}: extraction skipped")]
    private static partial void LogAlreadyFinished(ILogger logger, Guid evidenceId, EvidenceStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Extraction of evidence {EvidenceId} failed with {ErrorCode}")]
    private static partial void LogExtractionFailed(ILogger logger, Guid evidenceId, string errorCode);
}

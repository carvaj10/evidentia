using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;

// POST /extract of services/document-engine (packages/contracts/extraction.schema.json). Called
// only from the background extraction, never inside a
// request. Failures come back as EvidenceErrors.ExtractionFailed (the file can't be read: retrying
// won't help) or EvidenceErrors.DocumentEngineUnavailable (still failing after the client's own
// retries). A cancelled token still throws.
public interface IDocumentEngineClient
{
    Task<Result<DocumentExtraction>> ExtractAsync(DocumentExtractionRequest request, CancellationToken cancellationToken = default);
}

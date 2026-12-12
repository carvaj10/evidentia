using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;

// StoragePath is relative to the storage root the engine shares with the API: the file never
// travels over HTTP.
public sealed record DocumentExtractionRequest(
    Guid EvidenceId,
    Guid CaseId,
    string StoragePath,
    EvidenceType Type,
    string ContentType);

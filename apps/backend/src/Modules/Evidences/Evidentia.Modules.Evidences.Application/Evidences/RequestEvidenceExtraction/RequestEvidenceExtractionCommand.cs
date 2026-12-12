using Evidentia.Common.Application.Messaging;

namespace Evidentia.Modules.Evidences.Application.Evidences.RequestEvidenceExtraction;

// Retries a failed extraction, or starts one that was not started on upload.
public sealed record RequestEvidenceExtractionCommand(Guid CaseId, Guid EvidenceId) : ICommand;

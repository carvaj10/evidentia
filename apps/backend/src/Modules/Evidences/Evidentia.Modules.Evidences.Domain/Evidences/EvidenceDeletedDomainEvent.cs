using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

// StoragePath: the file to remove once the row is gone.
public sealed class EvidenceDeletedDomainEvent(Guid evidenceId, Guid caseId, string storagePath) : DomainEvent
{
    public Guid EvidenceId { get; init; } = evidenceId;

    public Guid CaseId { get; init; } = caseId;

    public string StoragePath { get; init; } = storagePath;
}

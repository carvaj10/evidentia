using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

public sealed class EvidenceUploadedDomainEvent(Guid evidenceId, Guid caseId) : DomainEvent
{
    public Guid EvidenceId { get; init; } = evidenceId;

    public Guid CaseId { get; init; } = caseId;
}

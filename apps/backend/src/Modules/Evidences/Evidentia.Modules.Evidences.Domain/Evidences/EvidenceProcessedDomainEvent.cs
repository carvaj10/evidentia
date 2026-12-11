using Evidentia.Common.Domain;

namespace Evidentia.Modules.Evidences.Domain.Evidences;

public sealed class EvidenceProcessedDomainEvent(Guid evidenceId, Guid caseId, int pages) : DomainEvent
{
    public Guid EvidenceId { get; init; } = evidenceId;

    public Guid CaseId { get; init; } = caseId;

    public int Pages { get; init; } = pages;
}

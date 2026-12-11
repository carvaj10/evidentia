using Evidentia.Common.Application.EventBus;

namespace Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

// An evidence of the case was deleted (Analyses removes its analysis and marks the case ones stale).
public sealed class EvidenceDeletedIntegrationEvent(Guid id, DateTime occurredOnUtc, Guid caseId, Guid evidenceId)
    : IntegrationEvent(id, occurredOnUtc)
{
    public Guid CaseId { get; init; } = caseId;

    public Guid EvidenceId { get; init; } = evidenceId;
}

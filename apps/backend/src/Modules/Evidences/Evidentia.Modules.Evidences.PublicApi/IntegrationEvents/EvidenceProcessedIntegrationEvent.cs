using Evidentia.Common.Application.EventBus;

namespace Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

// An evidence of the case has its text: the case changed (Analyses marks its case analyses stale).
public sealed class EvidenceProcessedIntegrationEvent(Guid id, DateTime occurredOnUtc, Guid caseId, Guid evidenceId)
    : IntegrationEvent(id, occurredOnUtc)
{
    public Guid CaseId { get; init; } = caseId;

    public Guid EvidenceId { get; init; } = evidenceId;
}

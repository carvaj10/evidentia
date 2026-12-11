using Evidentia.Common.Application.EventBus;

namespace Evidentia.Modules.Cases.PublicApi.IntegrationEvents;

// The owner rewrote the case description (Analyses marks its case analyses stale). Carries no
// text: whoever needs it reads ICasesApi.
public sealed class CaseDescriptionChangedIntegrationEvent(Guid id, DateTime occurredOnUtc, Guid caseId)
    : IntegrationEvent(id, occurredOnUtc)
{
    public Guid CaseId { get; init; } = caseId;
}

using Evidentia.Common.Domain;

namespace Evidentia.Modules.Cases.Domain.Cases;

public sealed class CaseDescriptionChangedDomainEvent(Guid caseId) : DomainEvent
{
    public Guid CaseId { get; init; } = caseId;
}

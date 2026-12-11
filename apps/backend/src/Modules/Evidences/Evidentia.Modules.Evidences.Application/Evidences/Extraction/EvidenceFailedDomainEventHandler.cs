using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.Extraction;

// error_code is a catalog code: the frontend shows its text (GET /api/error-catalog).
public sealed class EvidenceFailedDomainEventHandler(ICaseEventPublisher caseEventPublisher)
    : IDomainEventHandler<EvidenceFailedDomainEvent>
{
    public Task Handle(EvidenceFailedDomainEvent domainEvent, CancellationToken cancellationToken) =>
        caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceFailed,
            new { domainEvent.EvidenceId, domainEvent.ErrorCode },
            cancellationToken);
}

using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Realtime;
using Evidentia.Modules.Evidences.Application.Abstractions.DocumentEngine;
using Evidentia.Modules.Evidences.Application.Evidences.Extraction;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.Application.Evidences.UploadEvidence;

// After the commit. If it is retried, the extraction may be enqueued twice: the second run finds
// the evidence already processed and does nothing.
public sealed class EvidenceUploadedDomainEventHandler(
    IMessageScheduler messageScheduler,
    ICaseEventPublisher caseEventPublisher,
    IEvidenceExtractionSettings extractionSettings)
    : IDomainEventHandler<EvidenceUploadedDomainEvent>
{
    public async Task Handle(EvidenceUploadedDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (extractionSettings.ExtractOnUpload)
        {
            await messageScheduler.EnqueueAsync(new ExtractEvidence(domainEvent.EvidenceId), cancellationToken);
        }

        await caseEventPublisher.PublishAsync(
            domainEvent.CaseId,
            CaseEventTypes.EvidenceUploaded,
            new { domainEvent.EvidenceId },
            cancellationToken);
    }
}

using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Analyses.Application.Analyses.MarkStale;

// A new evidence has its text: the case analyses written before it no longer see the whole case.
// Idempotent: a stale analysis stays stale.
public sealed class EvidenceProcessedIntegrationEventHandler(
    IAnalysisRepository analysisRepository,
    IAnalysesUnitOfWork unitOfWork)
{
    public async Task Handle(EvidenceProcessedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        IReadOnlyList<Analysis> analyses = await analysisRepository.GetCurrentCaseAnalysesAsync(
            integrationEvent.CaseId,
            cancellationToken);

        foreach (Analysis analysis in analyses)
        {
            analysis.MarkStale();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

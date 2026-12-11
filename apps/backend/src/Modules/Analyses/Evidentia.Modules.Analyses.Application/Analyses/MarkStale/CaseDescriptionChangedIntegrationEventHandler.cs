using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Cases.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Analyses.Application.Analyses.MarkStale;

// The case analyses may cite the old description. Idempotent: a stale analysis stays stale.
public sealed class CaseDescriptionChangedIntegrationEventHandler(
    IAnalysisRepository analysisRepository,
    IAnalysesUnitOfWork unitOfWork)
{
    public async Task Handle(CaseDescriptionChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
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

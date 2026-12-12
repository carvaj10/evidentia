using Evidentia.Modules.Analyses.Application.Abstractions.Data;
using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Evidences.PublicApi.IntegrationEvents;

namespace Evidentia.Modules.Analyses.Application.Analyses.RemoveEvidence;

// The evidence is gone: its own analysis goes with it, and the case analyses that read it are
// outdated (they keep their citations to it, which the frontend shows as a deleted evidence).
// Idempotent: a second delivery finds nothing to remove.
public sealed class EvidenceDeletedIntegrationEventHandler(
    IAnalysisRepository analysisRepository,
    IAnalysesUnitOfWork unitOfWork)
{
    public async Task Handle(EvidenceDeletedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        Analysis? documentAnalysis = await analysisRepository.GetDocumentAnalysisAsync(
            integrationEvent.EvidenceId,
            cancellationToken);

        if (documentAnalysis is not null)
        {
            analysisRepository.Remove(documentAnalysis);
        }

        IReadOnlyList<Analysis> caseAnalyses = await analysisRepository.GetCurrentCaseAnalysesAsync(
            integrationEvent.CaseId,
            cancellationToken);

        foreach (Analysis analysis in caseAnalyses)
        {
            analysis.MarkStale();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

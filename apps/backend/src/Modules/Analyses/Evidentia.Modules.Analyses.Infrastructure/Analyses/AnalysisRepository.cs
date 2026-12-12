using Evidentia.Modules.Analyses.Domain.Analyses;
using Evidentia.Modules.Analyses.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.Modules.Analyses.Infrastructure.Analyses;

internal sealed class AnalysisRepository(AnalysesDbContext context) : IAnalysisRepository
{
    public async Task<IReadOnlyCollection<Guid>> GetAnalyzedEvidenceIdsAsync(
        Guid caseId,
        CancellationToken cancellationToken = default)
    {
        List<Guid> evidenceIds = await context.Analyses
            .Where(a => a.CaseId == caseId && a.Scope == AnalysisScope.Document && a.EvidenceId != null)
            .Select(a => a.EvidenceId!.Value)
            .ToListAsync(cancellationToken);

        return evidenceIds.ToHashSet();
    }

    public async Task<IReadOnlyList<Analysis>> GetCurrentCaseAnalysesAsync(
        Guid caseId,
        CancellationToken cancellationToken = default) =>
        await context.Analyses
            .Where(a => a.CaseId == caseId && a.Scope == AnalysisScope.Case && !a.Stale)
            .ToListAsync(cancellationToken);

    public Task<Analysis?> GetDocumentAnalysisAsync(Guid evidenceId, CancellationToken cancellationToken = default) =>
        context.Analyses.SingleOrDefaultAsync(
            a => a.EvidenceId == evidenceId && a.Scope == AnalysisScope.Document,
            cancellationToken);

    public void Insert(Analysis analysis) => context.Analyses.Add(analysis);

    public void Remove(Analysis analysis) => context.Analyses.Remove(analysis);
}

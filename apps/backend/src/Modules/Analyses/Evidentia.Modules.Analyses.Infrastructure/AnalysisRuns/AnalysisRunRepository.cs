using Evidentia.Modules.Analyses.Domain.AnalysisRuns;
using Evidentia.Modules.Analyses.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.Modules.Analyses.Infrastructure.AnalysisRuns;

internal sealed class AnalysisRunRepository(AnalysesDbContext context) : IAnalysisRunRepository
{
    public Task<AnalysisRun?> GetAsync(Guid runId, CancellationToken cancellationToken = default) =>
        context.AnalysisRuns.SingleOrDefaultAsync(r => r.Id == runId, cancellationToken);

    public Task<AnalysisRun?> GetActiveAsync(Guid caseId, CancellationToken cancellationToken = default) =>
        context.AnalysisRuns.SingleOrDefaultAsync(
            r => r.CaseId == caseId && (r.Status == AnalysisRunStatus.Queued || r.Status == AnalysisRunStatus.Running),
            cancellationToken);

    public void Insert(AnalysisRun run) => context.AnalysisRuns.Add(run);
}

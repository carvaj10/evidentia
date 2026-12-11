using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.Modules.Evidences.Infrastructure.Evidences;

internal sealed class EvidenceRepository(EvidencesDbContext context) : IEvidenceRepository
{
    // Pages are owned by the evidence: EF loads them with it.
    public Task<Evidence?> GetAsync(Guid evidenceId, CancellationToken cancellationToken = default) =>
        context.Evidences.SingleOrDefaultAsync(e => e.Id == evidenceId, cancellationToken);

    public Task<int> CountInCaseAsync(Guid caseId, CancellationToken cancellationToken = default) =>
        context.Evidences.CountAsync(e => e.CaseId == caseId, cancellationToken);

    public Task<string?> GetFileNameByHashAsync(Guid caseId, string sha256, CancellationToken cancellationToken = default) =>
        context.Evidences
            .Where(e => e.CaseId == caseId && e.Sha256 == sha256)
            .Select(e => e.FileName)
            .FirstOrDefaultAsync(cancellationToken);

    public void Insert(Evidence evidence) => context.Evidences.Add(evidence);

    public void Remove(Evidence evidence) => context.Evidences.Remove(evidence);
}

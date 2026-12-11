using Evidentia.Modules.Cases.Domain.Cases;
using Evidentia.Modules.Cases.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Evidentia.Modules.Cases.Infrastructure.Cases;

internal sealed class CaseRepository(CasesDbContext context) : ICaseRepository
{
    public Task<Case?> GetWithMembersAsync(Guid caseId, CancellationToken cancellationToken = default) =>
        context.Cases
            .Include(c => c.Members)
            .SingleOrDefaultAsync(c => c.Id == caseId, cancellationToken);

    public void Insert(Case @case) => context.Cases.Add(@case);

    public void AddMember(CaseMember member) => context.CaseMembers.Add(member);
}

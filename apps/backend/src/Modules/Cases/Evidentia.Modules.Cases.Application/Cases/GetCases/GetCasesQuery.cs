using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Application.Paging;

namespace Evidentia.Modules.Cases.Application.Cases.GetCases;

// The signed-in user's cases: the ones they own and the ones they were invited to.
public sealed record GetCasesQuery(int Page, int PageSize) : IQuery<PagedList<CaseSummaryResponse>>, IPagedQuery;

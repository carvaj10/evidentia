namespace Evidentia.Common.Application.Paging;

// Paged response wrapper, companion to IPagedQuery: every paged list query returns this instead
// of an ad hoc paging shape.
public sealed record PagedList<T>(IReadOnlyCollection<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

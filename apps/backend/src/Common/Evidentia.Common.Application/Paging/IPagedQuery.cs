namespace Evidentia.Common.Application.Paging;

public interface IPagedQuery
{
    int Page { get; }

    int PageSize { get; }
}

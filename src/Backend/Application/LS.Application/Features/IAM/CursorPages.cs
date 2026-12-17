using System.Collections.ObjectModel;
using LS.SharedKernel.Dtos.Common;

namespace LS.Application.Features.IAM;

/// <summary>Pages a list that is already in memory, such as one merged from the module catalogue and a workspace's own rows.</summary>
internal static class CursorPages
{
    public static PagedResponse<T, Guid> ToCursorPage<T>(
        this IReadOnlyCollection<T> items, Func<T, Guid> id, Guid? cursor, int pageSize, Func<IEnumerable<T>, IEnumerable<T>> order)
    {
        var after = cursor ?? Guid.Empty;
        var page = items.Where(item => id(item).CompareTo(after) > 0).OrderBy(id).Take(pageSize + 1).ToList();
        var hasNextPage = page.Count > pageSize;
        if (hasNextPage)
        {
            page.RemoveAt(pageSize);
        }

        return new PagedResponse<T, Guid>
        {
            Items = new Collection<T>([.. order(page)]),
            TotalRecords = items.Count,
            TotalPages = (items.Count + pageSize - 1) / pageSize,
            CurrentPage = 1,
            PageSize = pageSize,
            HasNextPage = hasNextPage,
            IsFirstPage = after == Guid.Empty,
            NextCursor = hasNextPage ? id(page[^1]) : Guid.Empty
        };
    }
}

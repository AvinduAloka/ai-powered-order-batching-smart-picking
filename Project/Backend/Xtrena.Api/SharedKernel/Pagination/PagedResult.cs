using System;

namespace Xtrena.Api.SharedKernel.Pagination;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages
)
{
    public static PagedResult<T> Create(
        IReadOnlyList<T> items, int pageNumber, int pageSize, int totalCount)
    {
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        return new PagedResult<T>(items, pageNumber, pageSize, totalCount, totalPages);
    }
}

public static class Paging
{
    // Clamp user input before it reaches Skip/Take.
    public static(int Page, int Size, int Skip) Normalise(int page, int size)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = Math.Clamp(size, 1, 200);
        return (safePage, safeSize, (safePage - 1) * safeSize);
    }
}
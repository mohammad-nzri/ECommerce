using ECommerce.SharedKernel.Paging;

namespace ECommerce.Application.DTOs.Common;

public sealed record PagedResponse<T>
{
    public required IReadOnlyList<T> Items { get; init; }

    /// <example>1</example>
    public int Page { get; init; }

    /// <example>12</example>
    public int PageSize { get; init; }

    /// <example>42</example>
    public long TotalCount { get; init; }

    /// <example>4</example>
    public int TotalPages { get; init; }

    public bool HasNext { get; init; }

    public bool HasPrevious { get; init; }

    public static PagedResponse<T> From(PagedResult<T> result) => new()
    {
        Items = result.Items,
        Page = result.Page,
        PageSize = result.PageSize,
        TotalCount = result.TotalCount,
        TotalPages = result.TotalPages,
        HasNext = result.HasNext,
        HasPrevious = result.HasPrevious
    };
}

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public class QueryParams
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    private int _page = DefaultPage;
    private int _pageSize = DefaultPageSize;

    public string? Search { get; set; }
    public string? Sort { get; set; }

    /// <summary>asc | desc</summary>
    public string Order { get; set; } = "asc";

    public int Page
    {
        get => _page;
        set => _page = value < 1 ? DefaultPage : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value < 1 ? DefaultPageSize : Math.Min(value, MaxPageSize);
    }

    public bool IsDescending => string.Equals(Order, "desc", StringComparison.OrdinalIgnoreCase);
    public int Skip => (Page - 1) * PageSize;
}

public static class QueryableExtensions
{
    public static IQueryable<T> ApplySort<T>(
        this IQueryable<T> query,
        string? sort,
        string? order,
        IReadOnlyDictionary<string, Expression<Func<T, object>>> sortMap,
        Expression<Func<T, object>> defaultSort,
        bool defaultDescending = false)
    {
        var hasSort = !string.IsNullOrWhiteSpace(sort) && sortMap.TryGetValue(sort.Trim(), out _);
        var keySelector = hasSort ? sortMap[sort!.Trim()] : defaultSort;
        var descending = hasSort
            ? string.Equals(order, "desc", StringComparison.OrdinalIgnoreCase)
            : (string.IsNullOrWhiteSpace(order) ? defaultDescending : string.Equals(order, "desc", StringComparison.OrdinalIgnoreCase));

        return descending ? query.OrderByDescending(keySelector) : query.OrderBy(keySelector);
    }

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        QueryParams queryParams,
        CancellationToken ct = default)
    {
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip(queryParams.Skip)
            .Take(queryParams.PageSize)
            .ToListAsync(ct);

        return new PagedResult<T>(items, queryParams.Page, queryParams.PageSize, totalCount);
    }
}

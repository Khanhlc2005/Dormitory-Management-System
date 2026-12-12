using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public class QueryParams
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    public string? Search { get; set; }
    public string? Sort { get; set; }

    /// <summary>asc | desc</summary>
    public string? Order { get; set; } = "asc";

    /// <summary>Gia tri tho de FluentValidation tra 400 khi sai; dung EffectivePage/EffectivePageSize/ToPagedResultAsync khi phan trang.</summary>
    public int Page { get; set; } = DefaultPage;

    public int PageSize { get; set; } = DefaultPageSize;

    public int EffectivePage => Page < 1 ? DefaultPage : Page;
    public int EffectivePageSize => PageSize < 1 ? DefaultPageSize : Math.Min(PageSize, MaxPageSize);

    public bool IsDescending => string.Equals(Order, "desc", StringComparison.OrdinalIgnoreCase);
    public int Skip => (EffectivePage - 1) * EffectivePageSize;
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
        var page = queryParams.EffectivePage;
        var pageSize = queryParams.EffectivePageSize;
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip(queryParams.Skip)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedResult<T>(items, page, pageSize, totalCount);
    }
}

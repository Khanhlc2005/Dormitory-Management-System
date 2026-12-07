namespace Dorm.Application.Modules.Housing._Temp;

// TODO(M3-shared): thay bang PagedResult<T> / QueryParams cua Shared kit khi M3 merge.
public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public class ListQuery
{
    public string? Search { get; set; }
    public string? Sort { get; set; }
    /// <summary>asc | desc</summary>
    public string Order { get; set; } = "asc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

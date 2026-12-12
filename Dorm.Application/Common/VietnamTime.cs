namespace Dorm.Application.Common;

/// <summary>
/// Helper quy doi gio nghiep vu theo mui gio Asia/Ho_Chi_Minh dung chung TimeProvider trong DI,
/// va escape ky tu wildcard cho truy van ILike trong PostgreSQL.
/// </summary>
public static class VietnamTime
{
    public static readonly TimeZoneInfo Zone = ResolveZone();

    public static DateTime UtcNow(TimeProvider timeProvider) => timeProvider.GetUtcNow().UtcDateTime;

    public static DateOnly Today(TimeProvider timeProvider)
    {
        var vn = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Zone);
        return DateOnly.FromDateTime(vn.DateTime);
    }

    public static DateTime ToUtcStartOfDay(DateOnly vnDate)
    {
        var localUnspecified = vnDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localUnspecified, Zone);
    }

    /// <summary>Escape \, %, _ trong tu khoa tim kiem ILike.</summary>
    public static string EscapeLike(string input) =>
        input
            .Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");

    private static TimeZoneInfo ResolveZone()
    {
        foreach (var id in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.CreateCustomTimeZone("Asia/Ho_Chi_Minh", TimeSpan.FromHours(7), "Vietnam", "Vietnam");
    }
}

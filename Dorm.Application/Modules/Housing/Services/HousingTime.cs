namespace Dorm.Application.Modules.Housing.Services;

/// <summary>"Hom nay" theo gio Asia/Ho_Chi_Minh, lay qua TimeProvider de test duoc.</summary>
public static class HousingTime
{
    private static readonly TimeZoneInfo VnTimeZone = FindVnTimeZone();

    // Older Windows installations may not resolve the IANA id, so fall back to the Windows id.
    private static TimeZoneInfo FindVnTimeZone() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Asia/Ho_Chi_Minh", out var zone)
        || TimeZoneInfo.TryFindSystemTimeZoneById("SE Asia Standard Time", out zone)
            ? zone
            : throw new TimeZoneNotFoundException(
                "Vietnam time zone not found: tried 'Asia/Ho_Chi_Minh' and 'SE Asia Standard Time'.");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), VnTimeZone).DateTime);
}

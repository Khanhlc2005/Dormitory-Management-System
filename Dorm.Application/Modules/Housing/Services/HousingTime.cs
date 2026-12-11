namespace Dorm.Application.Modules.Housing.Services;

/// <summary>"Hom nay" theo gio Asia/Ho_Chi_Minh, lay qua TimeProvider de test duoc.</summary>
public static class HousingTime
{
    private static readonly TimeZoneInfo VnTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), VnTimeZone).DateTime);
}

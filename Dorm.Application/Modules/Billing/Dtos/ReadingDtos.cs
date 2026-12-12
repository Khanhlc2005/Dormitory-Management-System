using Dorm.Application.Modules.Housing._Temp;

namespace Dorm.Application.Modules.Billing.Dtos;

/// <summary>Sort: month (mac dinh, moi nhat truoc), room, consumption, readingDate.</summary>
public class ReadingListQuery : ListQuery
{
    public int? RoomId { get; set; }
    public int? BuildingId { get; set; }
    /// <summary>yyyy-MM</summary>
    public string? Month { get; set; }
    /// <summary>Electricity | Water</summary>
    public string? UtilityType { get; set; }
}

/// <summary>Month dang yyyy-MM. IsLocked = da co hoa don chua huy cho phong/thang nay (BR-23).</summary>
public record ReadingDto(int Id, int RoomId, string RoomNumber, int BuildingId, string BuildingCode,
    string Month, string UtilityType, decimal PreviousReading, decimal CurrentReading, decimal Consumption,
    int TariffId, string TariffCode, decimal UnitPrice, int ReaderId, string ReaderName,
    DateOnly ReadingDate, string Source, bool IsLocked);

/// <summary>
/// PreviousReading: bo trong de he thong tu dien tu reading gan nhat (BR-21);
/// chi bat buoc voi reading dau tien cua phong + loai. Reader = user dang dang nhap.
/// </summary>
public record CreateReadingRequest(int RoomId, string Month, string UtilityType,
    decimal? PreviousReading, decimal CurrentReading, DateOnly ReadingDate);

/// <summary>Chi sua chi so moi va ngay ghi; phong, thang, loai, tariff giu nguyen.</summary>
public record UpdateReadingRequest(decimal CurrentReading, DateOnly ReadingDate);

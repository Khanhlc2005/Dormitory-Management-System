using Dorm.Application.Common;

namespace Dorm.Application.Modules.Housing.Dtos;

/// <summary>
/// <c>From</c> va <c>To</c> di cung nhau: moi phong co them <c>IsAvailable</c> cho khoang do (D-99).
/// <c>Available=true</c> chi giu phong con cho trong khoang do./// </summary>
public class RoomListQuery : QueryParams
{
    public int? BuildingId { get; set; }
    public bool? IsActive { get; set; }
    /// <summary>Active (mac dinh) | Inactive | All (D-102); <c>IsActive</c> cu thang <c>Status</c>.</summary>
    public string? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public bool? Available { get; set; }
}

/// <summary>
/// CurrentOccupants: so hop dong phu hom nay (BR-06). IsOccupied: CurrentOccupants &gt;= Capacity.
/// IsAvailable: chi co khi truyen from/to.
/// </summary>
public record RoomDto(int Id, int BuildingId, string BuildingCode, string RoomNumber, int Floor,
    int Capacity, decimal MonthlyRentPerPerson, bool IsActive, int CurrentOccupants, bool IsOccupied, bool? IsAvailable);
public record CreateRoomRequest(int BuildingId, string RoomNumber, int Floor, int Capacity, decimal MonthlyRentPerPerson);
public record UpdateRoomRequest(string RoomNumber, int Floor, int Capacity, decimal MonthlyRentPerPerson, bool IsActive);

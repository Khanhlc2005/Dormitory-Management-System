using Dorm.Application.Modules.Housing._Temp;

namespace Dorm.Application.Modules.Housing.Dtos;

public class RoomListQuery : ListQuery
{
    public int? BuildingId { get; set; }
    public bool? IsActive { get; set; }
}

public record RoomDto(int Id, int BuildingId, string BuildingCode, string RoomNumber, int Floor,
    int Capacity, decimal MonthlyRentPerBed, bool IsActive, int BedCount);
public record RoomDetailDto(int Id, int BuildingId, string BuildingCode, string RoomNumber, int Floor,
    int Capacity, decimal MonthlyRentPerBed, bool IsActive, IReadOnlyList<BedDto> Beds);
public record CreateRoomRequest(int BuildingId, string RoomNumber, int Floor, int Capacity, decimal MonthlyRentPerBed);
public record UpdateRoomRequest(string RoomNumber, int Floor, int Capacity, decimal MonthlyRentPerBed, bool IsActive);

using Dorm.Application.Modules.Housing._Temp;

namespace Dorm.Application.Modules.Housing.Dtos;

public class BuildingListQuery : ListQuery { public bool? IsActive { get; set; } }

public record BuildingDto(int Id, string Code, string Name, string? Address, bool IsActive, int TotalRooms, int TotalBeds);
public record CreateBuildingRequest(string Code, string Name, string? Address);
public record UpdateBuildingRequest(string Code, string Name, string? Address, bool IsActive);

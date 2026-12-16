using Dorm.Application.Common;

namespace Dorm.Application.Modules.Housing.Dtos;

public class BuildingListQuery : QueryParams { public bool? IsActive { get; set; } }

public record BuildingDto(int Id, string Code, string Name, string? Address, bool IsActive, int TotalRooms, int TotalCapacity);
public record CreateBuildingRequest(string Code, string Name, string? Address);
public record UpdateBuildingRequest(string Code, string Name, string? Address, bool IsActive);

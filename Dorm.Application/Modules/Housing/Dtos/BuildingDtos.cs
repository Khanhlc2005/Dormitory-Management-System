using Dorm.Application.Common;

namespace Dorm.Application.Modules.Housing.Dtos;

/// <summary>
/// <c>Status</c>: Active (mac dinh) | Inactive | All (D-102). <c>IsActive</c> cu van dung duoc va thang <c>Status</c>.
/// </summary>
public class BuildingListQuery : QueryParams
{
    public bool? IsActive { get; set; }
    public string? Status { get; set; }
}

public record BuildingDto(int Id, string Code, string Name, string? Address, bool IsActive, int TotalRooms, int TotalCapacity);
public record CreateBuildingRequest(string Code, string Name, string? Address);
public record UpdateBuildingRequest(string Code, string Name, string? Address, bool IsActive);

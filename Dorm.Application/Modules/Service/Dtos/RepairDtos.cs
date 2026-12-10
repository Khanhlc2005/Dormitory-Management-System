using Dorm.Application.Common;

namespace Dorm.Application.Modules.Service.Dtos;

public class RepairListQuery : QueryParams
{
    public int? BuildingId { get; set; }
    public string? Status { get; set; }
    /// <summary>true = chi lay Submitted/Assigned/InProgress (BR-40); false = chi lay Completed/Rejected/Cancelled.</summary>
    public bool? OpenOnly { get; set; }
}

public record RepairListItemDto(
    int Id,
    string RequestNo,
    int RoomId,
    string RoomNumber,
    int BuildingId,
    string BuildingCode,
    int? ResidentId,
    string? ResidentName,
    string Title,
    string Status,
    int? AssignedStaffId,
    string? AssignedStaffName,
    string? AssignedStaffCode,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public record RepairAssignmentDto(
    int Id,
    int StaffId,
    string StaffName,
    string? StaffCode,
    int AssignedBy,
    string AssignedByName,
    DateTime AssignedAt,
    bool IsCurrent,
    string? Note);

public record RepairStatusHistoryDto(
    int Id,
    string? FromStatus,
    string ToStatus,
    int ChangedBy,
    string ChangedByName,
    DateTime ChangedAt,
    string? Note);

public record RepairDetailDto(
    int Id,
    string RequestNo,
    int RoomId,
    string RoomNumber,
    int BuildingId,
    string BuildingCode,
    int? ResidentId,
    string? ResidentName,
    string Title,
    string Description,
    string Status,
    int CreatedBy,
    string CreatedByName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? CompletedAt,
    string? ResolutionNote,
    RepairAssignmentDto? CurrentAssignment,
    IReadOnlyList<RepairStatusHistoryDto> StatusHistory);

public record CreateRepairRequest(int RoomId, string Title, string Description);

public record AssignRepairRequest(int StaffId, string? Note);

public record ChangeRepairStatusRequest(string Action, string? Note = null, string? ResolutionNote = null);

public record AssignableStaffDto(int Id, string FullName, string? StaffCode, string Email, int OpenJobsCount);

public record RepairRoomOptionDto(int Id, string RoomNumber, int BuildingId, string BuildingCode, string BuildingName);

using Dorm.Application.Modules.Housing._Temp;

namespace Dorm.Application.Modules.Housing.Dtos;

public class ResidentListQuery : ListQuery { public string? Status { get; set; } }

public record ResidentDto(int Id, int UserId, string StudentCode, string FullName, DateOnly DateOfBirth,
    string Phone, string Email, string Status, int? ReviewedBy, DateTime? ReviewedAt, string? ReviewNote);
public record UpdateResidentRequest(string FullName, DateOnly DateOfBirth, string Phone, string Email, string? Status);
public record RejectResidentRequest(string ReviewNote);
public record ApproveResidentRequest(string? ReviewNote);

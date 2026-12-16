using Dorm.Application.Common;

namespace Dorm.Application.Modules.Housing.Dtos;

public class ContractListQuery : QueryParams
{
    public int? ResidentId { get; set; }
    /// <summary>Hop dong cua phong (D-98).</summary>
    public int? RoomId { get; set; }
    /// <summary>Active | Terminated | Expired (Expired tinh tu EndDate).</summary>
    public string? Status { get; set; }
}

public record ContractDto(int Id, int ResidentId, string ResidentName,
    int RoomId, string RoomNumber, int BuildingId, string BuildingCode,
    DateOnly StartDate, DateOnly EndDate, decimal MonthlyRent,
    string Status, string DisplayStatus, DateOnly? TerminatedAt, string? TerminationReason);
public record CreateContractRequest(int ResidentId, int RoomId, DateOnly StartDate, DateOnly EndDate);
public record TerminateContractRequest(DateOnly TerminatedAt, string Reason);

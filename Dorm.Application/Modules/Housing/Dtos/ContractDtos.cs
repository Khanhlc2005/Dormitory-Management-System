using Dorm.Application.Common;

namespace Dorm.Application.Modules.Housing.Dtos;

public class ContractListQuery : QueryParams
{
    public int? ResidentId { get; set; }
    public int? BedId { get; set; }
    /// <summary>Hop dong cua moi giuong trong phong (D-45).</summary>
    public int? RoomId { get; set; }
    /// <summary>Active | Terminated | Expired (Expired tinh tu EndDate).</summary>
    public string? Status { get; set; }
}

public record ContractDto(int Id, int ResidentId, string ResidentName, int BedId, string BedCode,
    int RoomId, string RoomNumber, int BuildingId, string BuildingCode,
    DateOnly StartDate, DateOnly EndDate, decimal MonthlyRent,
    string Status, string DisplayStatus, DateOnly? TerminatedAt, string? TerminationReason);
public record CreateContractRequest(int ResidentId, int BedId, DateOnly StartDate, DateOnly EndDate);
public record TerminateContractRequest(DateOnly TerminatedAt, string Reason);

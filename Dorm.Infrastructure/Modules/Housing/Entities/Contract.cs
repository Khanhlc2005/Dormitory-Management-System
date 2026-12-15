using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Housing.Entities;

public class Contract : BaseEntity
{
    public int ResidentId { get; set; }
    public int BedId { get; set; }
    /// <summary>D-98: hop dong gan Room. Tam nullable de Bed con ton tai den khi bo hang (migration sau lam NOT NULL).</summary>
    public int? RoomId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal MonthlyRent { get; set; }
    public ContractStatus Status { get; set; } = ContractStatus.Active;
    public DateOnly? TerminatedAt { get; set; }
    public string? TerminationReason { get; set; }

    public Resident Resident { get; set; } = null!;
    public Bed Bed { get; set; } = null!;
    public Room? Room { get; set; }
}

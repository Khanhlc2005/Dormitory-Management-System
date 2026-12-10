using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;

namespace Dorm.Infrastructure.Modules.Service.Entities;

public class MaintenanceRequest : BaseEntity
{
    public string RequestNo { get; set; } = string.Empty;
    public int? ResidentId { get; set; }
    public int RoomId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public RepairStatus Status { get; set; } = RepairStatus.Submitted;
    public int CreatedBy { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ResolutionNote { get; set; }

    public Resident? Resident { get; set; }
    public Room Room { get; set; } = null!;
    public AppUser CreatedByUser { get; set; } = null!;
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    public ICollection<RequestStatusHistory> StatusHistories { get; set; } = new List<RequestStatusHistory>();
}

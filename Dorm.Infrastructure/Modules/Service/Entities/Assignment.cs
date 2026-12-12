using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;

namespace Dorm.Infrastructure.Modules.Service.Entities;

public class Assignment : BaseEntity
{
    public int RequestId { get; set; }
    public int StaffId { get; set; }
    public int AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; }
    public bool IsCurrent { get; set; } = true;
    public string? Note { get; set; }

    public MaintenanceRequest Request { get; set; } = null!;
    public AppUser Staff { get; set; } = null!;
    public AppUser AssignedByUser { get; set; } = null!;
}

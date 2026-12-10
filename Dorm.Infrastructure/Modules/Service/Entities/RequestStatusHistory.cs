using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;

namespace Dorm.Infrastructure.Modules.Service.Entities;

public class RequestStatusHistory : BaseEntity
{
    public int RequestId { get; set; }
    public RepairStatus? FromStatus { get; set; }
    public RepairStatus ToStatus { get; set; }
    public int ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
    public string? Note { get; set; }

    public MaintenanceRequest Request { get; set; } = null!;
    public AppUser ChangedByUser { get; set; } = null!;
}

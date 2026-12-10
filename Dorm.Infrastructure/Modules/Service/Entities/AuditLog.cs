using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;

namespace Dorm.Infrastructure.Modules.Service.Entities;

public class AuditLog : BaseEntity
{
    public int? UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public DateTime Timestamp { get; set; }
    public string? IpAddress { get; set; }

    public AppUser? User { get; set; }
}

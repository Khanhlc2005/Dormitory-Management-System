using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;

namespace Dorm.Infrastructure.Modules.Housing.Entities;

public class Resident : BaseEntity
{
    public int UserId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public ResidentStatus Status { get; set; } = ResidentStatus.Pending;
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }

    public AppUser User { get; set; } = null!;
    public AppUser? Reviewer { get; set; }
    public List<Contract> Contracts { get; set; } = [];
}

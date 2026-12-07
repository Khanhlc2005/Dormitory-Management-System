using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Housing.Entities;

public class Bed : BaseEntity
{
    public int RoomId { get; set; }
    public string BedCode { get; set; } = string.Empty;
    public BedStatus Status { get; set; } = BedStatus.Available;

    public Room Room { get; set; } = null!;
    public List<Contract> Contracts { get; set; } = [];
}

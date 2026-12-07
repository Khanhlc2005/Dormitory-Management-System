using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Housing.Entities;

public class Building : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;

    public List<Room> Rooms { get; set; } = [];
}

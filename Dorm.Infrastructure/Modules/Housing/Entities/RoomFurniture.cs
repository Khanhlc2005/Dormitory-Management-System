using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Housing.Entities;

/// <summary>D-100: mot dong = mot loai noi that cua phong o mot trang thai; Quantity la so luong.</summary>
public class RoomFurniture : BaseEntity
{
    public int RoomId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public FurnitureStatus Status { get; set; } = FurnitureStatus.Available;

    public Room Room { get; set; } = null!;
}

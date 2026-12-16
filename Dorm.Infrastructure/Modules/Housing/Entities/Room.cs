using Dorm.Infrastructure.Common;

namespace Dorm.Infrastructure.Modules.Housing.Entities;

public class Room : BaseEntity
{
    public int BuildingId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public int Capacity { get; set; }
    public decimal MonthlyRentPerPerson { get; set; }
    public bool IsActive { get; set; } = true;

    public Building Building { get; set; } = null!;
    public List<Bed> Beds { get; set; } = [];
    public List<RoomFurniture> Furniture { get; set; } = [];
    public List<Contract> Contracts { get; set; } = [];
}

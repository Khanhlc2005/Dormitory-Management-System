using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;

namespace Dorm.Infrastructure.Modules.Billing.Entities;

/// <summary>Chi so dien/nuoc cua 1 phong trong 1 thang. Moi (Room, Month, UtilityType) chi 1 dong (BR-19).</summary>
public class UtilityReading : BaseEntity
{
    public int RoomId { get; set; }
    /// <summary>Luon la ngay 1 cua thang.</summary>
    public DateOnly Month { get; set; }
    public UtilityType UtilityType { get; set; }
    public decimal PreviousReading { get; set; }
    public decimal CurrentReading { get; set; }
    /// <summary>Cot tinh trong DB: CurrentReading - PreviousReading.</summary>
    public decimal Consumption { get; private set; }
    public int TariffId { get; set; }
    /// <summary>User ghi chi so (MaintenanceStaff hoac DormitoryAdmin, BR-22).</summary>
    public int ReaderId { get; set; }
    public DateOnly ReadingDate { get; set; }
    public ReadingSource Source { get; set; } = ReadingSource.Manual;

    public Room Room { get; set; } = null!;
    public Tariff Tariff { get; set; } = null!;
    public AppUser Reader { get; set; } = null!;
}

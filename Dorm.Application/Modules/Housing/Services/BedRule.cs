using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>
/// D-103: moi phong luon co dong noi that "Bed" (khong phan biet hoa thuong) voi tong so luong (Available + Broken)
/// khong nho hon Capacity. Goi sau khi da khoa dong Room (FOR UPDATE) hoac khi phong vua tao.
/// </summary>
public static class BedRule
{
    public const string Name = "Bed";

    public static bool IsBed(string name) => string.Equals(name, Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Bu dong Bed Available cho du Capacity; khong lam gi neu da du. Chua goi SaveChanges.</summary>
    public static async Task EnsureAsync(AppDbContext db, int roomId, int capacity, CancellationToken ct)
    {
        var beds = (await db.RoomFurniture.Where(f => f.RoomId == roomId).ToListAsync(ct))
            .Where(f => IsBed(f.Name)).ToList();
        var deficit = capacity - beds.Sum(f => f.Quantity);
        if (deficit <= 0) return;

        var available = beds.FirstOrDefault(f => f.Status == FurnitureStatus.Available);
        if (available is null)
            db.RoomFurniture.Add(new RoomFurniture
            {
                RoomId = roomId, Name = Name, Quantity = deficit, Status = FurnitureStatus.Available,
            });
        else
            available.Quantity += deficit;
    }
}

using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Infrastructure.Modules.Housing;

/// <summary>
/// HousingSeed v1 (chay sau AccessSeed, khi Seed:Enabled=true): 3 toa (A, B, C) x 6 phong x 4 giuong = 72 giuong.
/// Du lieu gia. Idempotent: chi them dong con thieu, khoa theo Code / (Toa, RoomNumber) / (Phong, BedCode);
/// khong ghi de dong da co (Admin co the da sua).
/// Ca dac biet cho Dashboard: 3 giuong Maintenance, phong C203 vo hieu hoa (khong co hop dong).
/// Kem ho so Resident Approved cho resident@dorm.test.
/// Cu dan va hop dong demo (HousingSeed.Demo.cs) bat rieng bang Seed:HousingDemo (D-94).
/// </summary>
public static partial class HousingSeed
{
    public const int Capacity = 4;

    public static readonly IReadOnlyList<(string Code, string Name, string Address)> Buildings =
    [
        ("A", "Toa A", "Khu ky tuc xa demo, day A"),
        ("B", "Toa B", "Khu ky tuc xa demo, day B"),
        ("C", "Toa C", "Khu ky tuc xa demo, day C"),
    ];

    /// <summary>Gia/giuong/thang (VND) theo toa va tang. A101 = 1.200.000 (khop vi du hoa don cua M2).</summary>
    public static decimal RentFor(string building, int floor) => (building, floor) switch
    {
        ("A", 1) => 1_200_000m,
        ("A", _) => 1_300_000m,
        ("B", 1) => 1_000_000m,
        ("B", _) => 1_100_000m,
        _ => 1_500_000m,
    };

    public static readonly IReadOnlySet<string> MaintenanceBeds = new HashSet<string> { "A103-4", "B202-2", "C101-1" };
    public static readonly IReadOnlySet<string> InactiveRooms = new HashSet<string> { "C203" };

    public static IEnumerable<(int Floor, string RoomNumber)> RoomsOf(string building) =>
        from floor in new[] { 1, 2 }
        from no in new[] { 1, 2, 3 }
        select (floor, $"{building}{floor}0{no}");

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var config = services.GetRequiredService<IConfiguration>();
        if (!config.GetValue<bool>("Seed:Enabled")) return;

        var db = services.GetRequiredService<AppDbContext>();
        var existing = await db.Buildings.Include(b => b.Rooms).ThenInclude(r => r.Beds).ToListAsync(ct);

        foreach (var (code, name, address) in Buildings)
        {
            var building = existing.FirstOrDefault(b => b.Code == code);
            if (building is null)
            {
                building = new Building { Code = code, Name = name, Address = address, IsActive = true };
                db.Buildings.Add(building);
            }

            foreach (var (floor, number) in RoomsOf(code))
            {
                var room = building.Rooms.FirstOrDefault(r => r.RoomNumber == number);
                if (room is null)
                {
                    room = new Room
                    {
                        RoomNumber = number, Floor = floor, Capacity = Capacity,
                        MonthlyRentPerBed = RentFor(code, floor), IsActive = !InactiveRooms.Contains(number),
                    };
                    building.Rooms.Add(room);
                }

                for (var i = 1; i <= Capacity; i++)
                {
                    var bedCode = $"{number}-{i}";
                    // Phong da co (Admin co the da giam Capacity): khong them vuot Capacity (BR-01).
                    if (room.Beds.Any(b => b.BedCode == bedCode) || room.Beds.Count >= room.Capacity) continue;
                    room.Beds.Add(new Bed
                    {
                        BedCode = bedCode,
                        Status = MaintenanceBeds.Contains(bedCode) ? BedStatus.Maintenance : BedStatus.Available,
                    });
                }
            }
        }
        await db.SaveChangesAsync(ct);
        await SeedDemoResidentAsync(db, ct);
        await SeedDemoStaysAsync(services, config, db, ct);
    }

    public const string DemoResidentEmail = "resident@dorm.test";
    public const string DemoStudentCode = "SV000001";

    private static async Task SeedDemoResidentAsync(AppDbContext db, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == DemoResidentEmail, ct);
        if (user is null) return;
        if (await db.Residents.AnyAsync(r => r.UserId == user.Id || r.Email == DemoResidentEmail
                || r.StudentCode == DemoStudentCode, ct)) return;

        db.Residents.Add(new Resident
        {
            UserId = user.Id, StudentCode = DemoStudentCode, FullName = user.FullName,
            DateOfBirth = new DateOnly(2005, 1, 15), Phone = "0900000001", Email = DemoResidentEmail,
            Status = ResidentStatus.Approved,
        });
        await db.SaveChangesAsync(ct);
    }
}

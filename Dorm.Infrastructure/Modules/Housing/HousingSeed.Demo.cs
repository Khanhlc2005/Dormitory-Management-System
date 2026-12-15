using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dorm.Infrastructure.Modules.Housing;

/// <summary>Mot hop dong trong bang seed; TerminatedAt != null thi EndDate bi cat ve ngay do (BR-15).</summary>
public record SeedStay(string Room, int Bed, DateOnly Start, DateOnly End, DateOnly? TerminatedAt = null)
{
    public string BedCode => $"{Room}-{Bed}";
}

public record SeedResident(string Email, string FullName, string StudentCode, ResidentStatus Status, params SeedStay[] Stays);

/// <summary>
/// Du lieu demo: 55 cu dan (44 Approved, 5 Pending, 3 Rejected, 3 Inactive) va hop dong tu 01/2026.
/// Bat bang Seed:HousingDemo (kem Seed:Enabled va Seed:DemoPassword), tach rieng de test cua module khac
/// chay voi DB khong co hop dong (D-94). Du lieu gia, ngay co dinh, idempotent.
/// 8 tai khoan dau trung voi BillingSeed cua M2 (cung email, phong, ngay vao) nen BillingSeed dung lai, khong tao trung.
/// Phong co chi so dien nuoc (A101, A102, A103, B101, B102, A201) chi co hop dong cua 8 tai khoan nay, rieng r5 co
/// them hop dong cu o C101 da Terminated. C202 de trong.
/// </summary>
public static partial class HousingSeed
{
    private static readonly DateOnly TermStart = new(2026, 6, 1);
    private static readonly DateOnly TermEnd = new(2027, 5, 31);
    private const string TerminationReason = "Moved out early (demo data).";
    private const string RejectionNote = "The student card could not be verified (demo data).";

    public static readonly IReadOnlyList<SeedResident> DemoResidents = BuildDemoResidents();

    private static List<SeedResident> BuildDemoResidents()
    {
        static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);
        static SeedStay Long(string room, int bed, DateOnly? start = null) => new(room, bed, start ?? TermStart, TermEnd);
        static SeedStay Ended(string room, int bed, DateOnly start, DateOnly end) => new(room, bed, start, end);
        static SeedStay Cut(string room, int bed, DateOnly start, DateOnly at) => new(room, bed, start, at, at);

        var list = new List<SeedResident>
        {
            // X: ca thang 11/2026 o A101; Y: vao 16/11/2026 (kiem tay hoa don cua M2).
            new(DemoResidentEmail, "Demo Resident", DemoStudentCode, ResidentStatus.Approved, Long("A101", 1)),
            new("billing.y@dorm.test", "Demo Resident Y", "SVB00002", ResidentStatus.Approved, Long("A101", 2, D(11, 16))),
            new("billing.r3@dorm.test", "Demo Resident 3", "SVB00003", ResidentStatus.Approved, Long("A102", 1)),
            new("billing.r4@dorm.test", "Demo Resident 4", "SVB00004", ResidentStatus.Approved, Long("A103", 1)),
            new("billing.r5@dorm.test", "Demo Resident 5", "SVB00005", ResidentStatus.Approved,
                Cut("C101", 2, D(1, 5), D(4, 30)), Long("B101", 1)),
            new("billing.r6@dorm.test", "Demo Resident 6", "SVB00006", ResidentStatus.Approved, Long("B101", 2)),
            new("billing.r7@dorm.test", "Demo Resident 7", "SVB00007", ResidentStatus.Approved, Long("B102", 1)),
            new("billing.r8@dorm.test", "Demo Resident 8", "SVB00008", ResidentStatus.Approved, Long("A201", 1)),
        };

        void Add(ResidentStatus status, params SeedStay[] stays)
        {
            var no = list.Count + 1;
            list.Add(new($"student{no:00}@dorm.test", $"Demo Student {no:00}", $"SV{100 + no:000000}", status, stays));
        }
        void Approved(params SeedStay[] stays) => Add(ResidentStatus.Approved, stays);

        // 26 hop dong con hieu luc: A202, B103, C201 day; A203, B202, C102 gan day; B201, B203, C103 mot nguoi.
        for (var bed = 1; bed <= 4; bed++) Approved(Long("A202", bed));
        Approved(Long("A203", 1));
        Approved(Long("A203", 2));
        Approved(Long("A203", 3, D(9, 15)));
        for (var bed = 1; bed <= 3; bed++) Approved(Long("B103", bed));
        Approved(Long("B103", 4, D(6, 15)));
        Approved(Long("B201", 1));
        Approved(Long("B202", 1));
        Approved(Long("B202", 3));
        Approved(Long("B202", 4, D(10, 20)));
        Approved(Long("B203", 1));
        Approved(Long("C101", 2));
        Approved(Long("C101", 3, D(11, 16)));
        for (var bed = 1; bed <= 3; bed++) Approved(Long("C102", bed));
        Approved(Long("C103", 1));
        for (var bed = 1; bed <= 4; bed++) Approved(Long("C201", bed));

        // Het han
        Approved(Ended("C102", 4, D(6, 1), D(10, 31)));
        Approved(Ended("A203", 4, D(7, 1), D(9, 30)));
        Approved(Ended("B201", 2, D(6, 1), D(11, 30)));
        Approved(Ended("B203", 2, D(6, 10), D(8, 31)));
        // Cham dut giua ky
        Approved(Cut("B201", 3, D(6, 1), D(9, 15)));
        Approved(Cut("B203", 3, D(6, 1), D(8, 20)));
        Approved(Cut("C103", 2, D(7, 1), D(10, 10)));
        // Tuong lai va chua co hop dong
        Approved(new SeedStay("C103", 3, D(1, 1, 2027), D(12, 31, 2027)));
        Approved();
        Approved();

        for (var i = 0; i < 5; i++) Add(ResidentStatus.Pending);
        for (var i = 0; i < 3; i++) Add(ResidentStatus.Rejected);
        Add(ResidentStatus.Inactive, Ended("B201", 4, D(6, 1), D(7, 31)));
        Add(ResidentStatus.Inactive, Ended("B203", 4, D(6, 1), D(9, 30)));
        Add(ResidentStatus.Inactive, Cut("C103", 4, D(6, 1), D(6, 30)));
        return list;
    }

    private static async Task SeedDemoStaysAsync(IServiceProvider services, IConfiguration config, AppDbContext db,
        CancellationToken ct)
    {
        if (!config.GetValue<bool>("Seed:HousingDemo")) return;
        var password = config["Seed:DemoPassword"];
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("HousingSeed");
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:HousingDemo=true nhung thieu Seed:DemoPassword; bo qua du lieu demo.");
            return;
        }

        try
        {
            await AddDemoStaysAsync(services.GetRequiredService<UserManager<AppUser>>(), db, password, logger, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Seed demo khong duoc lam sap app tren Azure.
            logger.LogError(ex, "HousingSeed loi, bo qua phan con lai cua du lieu demo.");
            db.ChangeTracker.Clear();
        }
    }

    private static async Task AddDemoStaysAsync(UserManager<AppUser> users, AppDbContext db, string password,
        ILogger logger, CancellationToken ct)
    {
        var adminId = (await users.FindByEmailAsync("admin@dorm.test"))?.Id;
        var beds = await db.Beds.AsNoTracking()
            .Select(b => new
            {
                b.Id, b.RoomId, b.BedCode, b.Status, b.Room.MonthlyRentPerBed, b.Room.Building.Code,
                Active = b.Room.IsActive && b.Room.Building.IsActive,
            })
            .ToListAsync(ct);
        var bedByCode = beds.Where(b => Buildings.Any(x => x.Code == b.Code)).ToDictionary(b => b.BedCode);

        for (var i = 0; i < DemoResidents.Count; i++)
        {
            var seed = DemoResidents[i];
            var user = await users.FindByEmailAsync(seed.Email);
            if (user is null)
            {
                user = new AppUser
                {
                    UserName = seed.Email, Email = seed.Email, EmailConfirmed = true,
                    FullName = seed.FullName, IsActive = true,
                };
                var created = await users.CreateAsync(user, password);
                if (!created.Succeeded)
                {
                    logger.LogWarning("HousingSeed: khong tao duoc tai khoan {Email}: {Errors}", seed.Email,
                        string.Join("; ", created.Errors.Select(e => e.Code)));
                    continue;
                }
            }
            if (!await users.IsInRoleAsync(user, Roles.Resident))
                await users.AddToRoleAsync(user, Roles.Resident);

            var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == user.Id, ct);
            if (resident is null)
            {
                if (await db.Residents.AnyAsync(r => r.Email == seed.Email || r.StudentCode == seed.StudentCode, ct))
                    continue;
                var rejected = seed.Status == ResidentStatus.Rejected;
                resident = new Resident
                {
                    UserId = user.Id, StudentCode = seed.StudentCode, FullName = seed.FullName,
                    DateOfBirth = new DateOnly(2005, 1, 15).AddDays(i * 11), Phone = $"09{i + 1:00000000}",
                    Email = seed.Email, Status = seed.Status,
                    ReviewNote = rejected ? RejectionNote : null,
                    ReviewedBy = rejected ? adminId : null,
                    ReviewedAt = rejected ? new DateTime(2026, 6, 1, 3, 0, 0, DateTimeKind.Utc) : null,
                };
                db.Residents.Add(resident);
                await db.SaveChangesAsync(ct);
            }

            foreach (var stay in seed.Stays)
            {
                // Admin da doi du lieu (giuong bao tri, phong vo hieu hoa, ho so khong con Approved) thi khong chen.
                if (!bedByCode.TryGetValue(stay.BedCode, out var bed) || !bed.Active || bed.Status == BedStatus.Maintenance)
                    continue;
                if (resident.Status != seed.Status) continue;
                // BR-11, BR-12 (D-90: moi trang thai deu giu cho). Cung ngay bat dau = da seed, ke ca khi da Terminate.
                var taken = await db.Contracts.AnyAsync(c =>
                    (c.ResidentId == resident.Id && c.StartDate == stay.Start)
                    || ((c.ResidentId == resident.Id || c.BedId == bed.Id)
                        && c.StartDate <= stay.End && stay.Start <= c.EndDate), ct);
                if (taken) continue;

                db.Contracts.Add(new Contract
                {
                    ResidentId = resident.Id, BedId = bed.Id, RoomId = bed.RoomId, StartDate = stay.Start, EndDate = stay.End,
                    MonthlyRent = bed.MonthlyRentPerBed,
                    Status = stay.TerminatedAt is null ? ContractStatus.Active : ContractStatus.Terminated,
                    TerminatedAt = stay.TerminatedAt,
                    TerminationReason = stay.TerminatedAt is null ? null : TerminationReason,
                });
                await db.SaveChangesAsync(ct);
            }
        }
    }
}

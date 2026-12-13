using Dorm.Application.Common;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dorm.Application.Modules.Billing;

/// <summary>
/// Du lieu demo cho Billing (chay sau AccessSeed, HousingSeed). Chi chay khi Seed:Enabled va Seed:BillingDemo = true.
/// - Tariff ELEC-2026 (3.000 d/kWh), WATER-2026 (15.000 d/m3) neu chua co tariff hien hanh.
/// - 7 cu dan demo co hop dong tu 01/06/2026 (Y vao A101 ngay 16/11/2026, khop kiem tay hoa don A101).
/// - Chi so 06 -> 10/2026 cho moi phong co nguoi; 11/2026 cho moi phong tru A101, A102, B101
///   (de demo import docs/xml-samples/valid.xml roi sinh hoa don thang 11).
/// - Phong tieu thu cao (A103, B101), thap (B102), bang 0 (A201) cho bao cao abnormal usage.
/// - Hoa don sinh qua InvoiceService (khong chen tay); thanh toan qua PaymentService:
///   Paid, PartiallyPaid, Unpaid qua han, Unpaid con han (thang 11) va 1 hoa don da huy roi sinh lai.
/// Idempotent: da co chi so hoac hoa don thi bo qua phan Billing (D-89).
/// </summary>
public static class BillingSeed
{
    public const string ElectricityCode = "ELEC-2026";
    public const string WaterCode = "WATER-2026";
    private static readonly DateOnly FirstMonth = new(2026, 6, 1);
    private static readonly DateOnly LastClosedMonth = new(2026, 10, 1);
    private static readonly DateOnly November = new(2026, 11, 1);

    /// <summary>Phong de trong thang 11 cho docs/xml-samples/valid.xml.</summary>
    public static readonly string[] XmlSampleRooms = ["A101", "A102", "B101"];

    /// <summary>(Email, Ho ten, Ma SV, Phong, Ngay vao). resident@dorm.test trung voi ho so seed cua M1.</summary>
    private static readonly (string Email, string Name, string StudentCode, string Room, DateOnly Start)[] Stays =
    [
        ("resident@dorm.test", "Demo Resident", "SV000001", "A101", new(2026, 6, 1)),          // X
        ("billing.y@dorm.test", "Demo Resident Y", "SVB00002", "A101", new(2026, 11, 16)),     // Y
        ("billing.r3@dorm.test", "Demo Resident 3", "SVB00003", "A102", new(2026, 6, 1)),
        ("billing.r4@dorm.test", "Demo Resident 4", "SVB00004", "A103", new(2026, 6, 1)),
        ("billing.r5@dorm.test", "Demo Resident 5", "SVB00005", "B101", new(2026, 6, 1)),
        ("billing.r6@dorm.test", "Demo Resident 6", "SVB00006", "B101", new(2026, 6, 1)),
        ("billing.r7@dorm.test", "Demo Resident 7", "SVB00007", "B102", new(2026, 6, 1)),
        ("billing.r8@dorm.test", "Demo Resident 8", "SVB00008", "A201", new(2026, 6, 1)),
    ];

    /// <summary>Tieu thu moi thang (dien kWh, nuoc m3) va chi so cuoi thang 10 cua tung phong.</summary>
    private static readonly Dictionary<string, (decimal Elec, decimal Water, decimal ElecOct, decimal WaterOct)> Usage = new()
    {
        ["A101"] = (150, 18, 1250, 300),   // chi so thang 11 lay tu valid.xml: 1250 -> 1400, 300 -> 318
        ["A102"] = (125, 14, 980, 210),
        ["A103"] = (480, 52, 3900, 480),   // cao
        ["B101"] = (180, 16, 2010, 405),
        ["B102"] = (12, 2, 260, 60),       // thap
        ["A201"] = (0, 0, 500, 100),       // bang 0
    };

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        var config = services.GetRequiredService<IConfiguration>();
        // Bat rieng bang Seed:BillingDemo (D-89): test cua module khac chay voi Seed:Enabled va DB khong co du lieu Billing
        if (!config.GetValue<bool>("Seed:Enabled") || !config.GetValue<bool>("Seed:BillingDemo")) return;
        var password = config["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;

        var db = services.GetRequiredService<AppDbContext>();
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("BillingSeed");

        var elec = await EnsureTariffAsync(db, ElectricityCode, UtilityType.Electricity, 3000, ct);
        var water = await EnsureTariffAsync(db, WaterCode, UtilityType.Water, 15000, ct);
        if (await db.UtilityReadings.AnyAsync(ct) || await db.Invoices.AnyAsync(ct)) return;

        var reader = await db.Users.FirstOrDefaultAsync(u => u.StaffCode == "ST001", ct);
        var finance = await db.Users.FirstOrDefaultAsync(u => u.Email == "finance@dorm.test", ct);
        var rooms = await db.Rooms.Include(r => r.Building).Include(r => r.Beds)
            .Where(r => Usage.Keys.Contains(r.RoomNumber)).ToDictionaryAsync(r => r.RoomNumber, ct);
        if (reader is null || finance is null || rooms.Count < Usage.Count || elec is null || water is null)
        {
            logger.LogWarning("BillingSeed bo qua: thieu ST001, finance@dorm.test, phong seed hoac tariff.");
            return;
        }

        await EnsureContractsAsync(db, users, password, rooms, ct);
        await AddReadingsAsync(db, rooms, elec, water, reader.Id, ct);
        await AddInvoicesAndPaymentsAsync(db, finance.Id, ct);
        logger.LogInformation("BillingSeed: da tao chi so 06-11/2026, hoa don va thanh toan demo.");
    }

    private static async Task<Tariff?> EnsureTariffAsync(AppDbContext db, string code, UtilityType type, decimal price, CancellationToken ct)
    {
        var existing = await db.Tariffs.FirstOrDefaultAsync(t => t.Code == code, ct);
        if (existing is not null) return existing;
        // Da co tariff hien hanh khac (D-19: 1 tariff hien hanh/loai) thi dung tariff do neu no phu thang 6
        var current = await db.Tariffs.FirstOrDefaultAsync(t => t.UtilityType == type && t.EffectiveTo == null, ct);
        if (current is not null) return current.EffectiveFrom <= FirstMonth ? current : null;

        var tariff = new Tariff { Code = code, UtilityType = type, UnitPrice = price, EffectiveFrom = new(2026, 1, 1) };
        db.Tariffs.Add(tariff);
        await db.SaveChangesAsync(ct);
        return tariff;
    }

    private static async Task EnsureContractsAsync(AppDbContext db, UserManager<AppUser> users, string password,
        Dictionary<string, Room> rooms, CancellationToken ct)
    {
        var bedIndex = new Dictionary<string, int>();
        foreach (var (email, name, code, roomNumber, start) in Stays)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, FullName = name, IsActive = true };
                if (!(await users.CreateAsync(user, password)).Succeeded) continue;
                await users.AddToRoleAsync(user, Roles.Resident);
            }

            var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == user.Id, ct);
            if (resident is null)
            {
                resident = new Resident
                {
                    UserId = user.Id, StudentCode = code, FullName = user.FullName, DateOfBirth = new(2005, 1, 15),
                    Phone = "0900000001", Email = email, Status = ResidentStatus.Approved,
                };
                db.Residents.Add(resident);
                await db.SaveChangesAsync(ct);
            }
            if (await db.Contracts.AnyAsync(c => c.ResidentId == resident.Id, ct)) continue;

            var room = rooms[roomNumber];
            var i = bedIndex.GetValueOrDefault(roomNumber);
            bedIndex[roomNumber] = i + 1;
            var bed = room.Beds.OrderBy(b => b.BedCode).ElementAt(i);
            db.Contracts.Add(new Contract
            {
                ResidentId = resident.Id, BedId = bed.Id, StartDate = start, EndDate = new(2027, 5, 31),
                MonthlyRent = room.MonthlyRentPerBed, Status = ContractStatus.Active,
            });
            await db.SaveChangesAsync(ct);
        }
    }

    private static async Task AddReadingsAsync(AppDbContext db, Dictionary<string, Room> rooms, Tariff elec, Tariff water,
        int readerId, CancellationToken ct)
    {
        foreach (var (roomNumber, u) in Usage)
        {
            var room = rooms[roomNumber];
            var lastMonth = XmlSampleRooms.Contains(roomNumber) ? LastClosedMonth : November;
            var months = (lastMonth.Year - FirstMonth.Year) * 12 + lastMonth.Month - FirstMonth.Month + 1;
            // Chi so cuoi thang 10 da biet; tinh nguoc ve thang 6
            var e = u.ElecOct - u.Elec * 5;
            var w = u.WaterOct - u.Water * 5;
            for (var m = 0; m < months; m++)
            {
                var month = FirstMonth.AddMonths(m);
                var date = month.AddMonths(1).AddDays(-1);
                db.UtilityReadings.AddRange(
                    new UtilityReading { RoomId = room.Id, Month = month, UtilityType = UtilityType.Electricity, PreviousReading = e, CurrentReading = e + u.Elec, TariffId = elec.Id, ReaderId = readerId, ReadingDate = date },
                    new UtilityReading { RoomId = room.Id, Month = month, UtilityType = UtilityType.Water, PreviousReading = w, CurrentReading = w + u.Water, TariffId = water.Id, ReaderId = readerId, ReadingDate = date });
                e += u.Elec;
                w += u.Water;
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task AddInvoicesAndPaymentsAsync(AppDbContext db, int financeId, CancellationToken ct)
    {
        // Sinh tung thang vao ngay 2 thang sau (gio VN) de hoa don cu co han thanh toan da qua (BR-31)
        for (var month = FirstMonth; month <= November; month = month.AddMonths(1))
        {
            var issue = month.AddMonths(1).AddDays(1);
            TimeProvider clock = month == November
                ? TimeProvider.System
                : new FixedClock(VietnamTime.ToUtcStartOfDay(issue).AddHours(9));
            var invoices = new InvoiceService(db, clock);
            await invoices.GenerateAsync(new GenerateInvoicesRequest(MonthText(month)), ct);
            db.ChangeTracker.Clear();
        }

        var payments = new PaymentService(db, TimeProvider.System, new InvoiceService(db, TimeProvider.System));
        var all = await db.Invoices.AsNoTracking().Include(i => i.Room)
            .Where(i => i.Month < November).OrderBy(i => i.Month).ThenBy(i => i.ContractId).ToListAsync(ct);

        foreach (var inv in all)
        {
            var paidAt = VietnamTime.ToUtcStartOfDay(inv.IssueDate.AddDays(3)).AddHours(10);
            var room = inv.Room.RoomNumber;
            decimal? amount = inv.Month.Month switch
            {
                6 or 7 => inv.TotalAmount,                                          // Paid
                8 when room == "B102" => null,                                     // huy roi sinh lai (ben duoi)
                8 => room == "A103" ? Math.Floor(inv.TotalAmount / 2) : inv.TotalAmount,   // A103 PartiallyPaid
                9 => room is "A101" or "A102" ? inv.TotalAmount : null,            // con lai: Unpaid qua han
                10 => room == "B101" ? Math.Floor(inv.TotalAmount / 3) : null,     // B101 PartiallyPaid, con lai qua han
                _ => null,
            };
            if (amount is > 0)
                await payments.AddAsync(inv.Id, new CreatePaymentRequest(amount.Value, room == "A102" ? "BankTransfer" : "Cash",
                    room == "A102" ? $"VCB-{inv.InvoiceNo}" : null, paidAt), financeId, ct);
            db.ChangeTracker.Clear();
        }

        // 1 hoa don da huy (BR-31) va ban sinh lai (so INV-...-2, D-74)
        var august = new DateOnly(2026, 8, 1);
        var toCancel = all.FirstOrDefault(i => i.Month == august && i.Room.RoomNumber == "B102");
        if (toCancel is not null)
        {
            var invoices = new InvoiceService(db, new FixedClock(VietnamTime.ToUtcStartOfDay(new DateOnly(2026, 9, 5)).AddHours(9)));
            await invoices.CancelAsync(toCancel.Id, new CancelInvoiceRequest("Seed demo: wrong water reading, invoice re-issued"), ct);
            db.ChangeTracker.Clear();
            await invoices.GenerateAsync(new GenerateInvoicesRequest(MonthText(august)), ct);
            db.ChangeTracker.Clear();
        }
    }

    private static string MonthText(DateOnly month) => month.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
    }
}

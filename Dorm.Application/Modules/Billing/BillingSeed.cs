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
/// Idempotent theo tung giai doan (D-89): chi so (1 lan SaveChanges), sinh hoa don (BR-30 tu bo qua), thanh toan, huy.
/// Loi trong seed chi ghi log, khong lam app dung khoi dong.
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

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("BillingSeed");
        try
        {
            await RunAsync(services, password, logger, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Seed demo khong duoc lam sap app tren Azure (review PR #21 diem 4)
            logger.LogError(ex, "BillingSeed loi, bo qua du lieu demo Billing.");
        }
    }

    private static async Task RunAsync(IServiceProvider services, string password, ILogger logger, CancellationToken ct)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var users = services.GetRequiredService<UserManager<AppUser>>();

        var elec = await EnsureTariffAsync(db, ElectricityCode, UtilityType.Electricity, 3000, ct);
        var water = await EnsureTariffAsync(db, WaterCode, UtilityType.Water, 15000, ct);
        var reader = await db.Users.FirstOrDefaultAsync(u => u.StaffCode == "ST001", ct);
        var finance = await db.Users.FirstOrDefaultAsync(u => u.Email == "finance@dorm.test", ct);
        var rooms = await db.Rooms.Include(r => r.Building).Include(r => r.Beds)
            .Where(r => Usage.Keys.Contains(r.RoomNumber)).ToDictionaryAsync(r => r.RoomNumber, ct);
        if (reader is null || finance is null || rooms.Count < Usage.Count || elec is null || water is null)
        {
            logger.LogWarning("BillingSeed bo qua: thieu ST001, finance@dorm.test, phong seed hoac tariff.");
            return;
        }

        // Phong seed da co chi so khong phai do seed tao (du lieu that) -> khong chen chuoi chi so demo
        var roomIds = rooms.Values.Select(r => r.Id).ToList();
        var seeded = await db.UtilityReadings.AnyAsync(r => roomIds.Contains(r.RoomId) && r.Month == FirstMonth, ct);
        if (!seeded && await db.UtilityReadings.AnyAsync(r => roomIds.Contains(r.RoomId), ct))
        {
            logger.LogWarning("BillingSeed bo qua: phong demo da co chi so that.");
            return;
        }

        await EnsureContractsAsync(db, users, password, rooms, logger, ct);
        if (!seeded) await AddReadingsAsync(db, rooms, elec, water, reader.Id, ct);
        await GenerateInvoicesAsync(db, logger, ct);
        await AddPaymentsAsync(db, finance.Id, logger, ct);
        await CancelAndRegenerateAsync(db, logger, ct);
        logger.LogInformation("BillingSeed: du lieu demo Billing 06-11/2026 da san sang.");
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
        Dictionary<string, Room> rooms, ILogger logger, CancellationToken ct)
    {
        foreach (var (email, name, code, roomNumber, start) in Stays)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, FullName = name, IsActive = true };
                if (!(await users.CreateAsync(user, password)).Succeeded)
                {
                    logger.LogWarning("BillingSeed: khong tao duoc tai khoan {Email}.", email);
                    continue;
                }
                await users.AddToRoleAsync(user, Roles.Resident);
            }

            var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == user.Id, ct);
            if (resident is null)
            {
                resident = new Resident
                {
                    UserId = user.Id, StudentCode = code, FullName = user.FullName, DateOfBirth = new(2005, 1, 15),
                    Phone = PhoneOf(code), Email = email, Status = ResidentStatus.Approved,
                };
                db.Residents.Add(resident);
                await db.SaveChangesAsync(ct);
            }
            if (await db.Contracts.AnyAsync(c => c.ResidentId == resident.Id, ct)) continue;

            // Giuong trong (Available, chua tung co hop dong) dau tien cua phong
            var room = rooms[roomNumber];
            var usedBeds = await db.Contracts.Where(c => c.Bed.RoomId == room.Id).Select(c => c.BedId).ToListAsync(ct);
            var bed = room.Beds.Where(b => b.Status == BedStatus.Available && !usedBeds.Contains(b.Id))
                .OrderBy(b => b.BedCode).FirstOrDefault();
            if (bed is null)
            {
                logger.LogWarning("BillingSeed: phong {Room} het giuong trong cho {Email}.", roomNumber, email);
                continue;
            }
            db.Contracts.Add(new Contract
            {
                ResidentId = resident.Id, BedId = bed.Id, RoomId = room.Id, StartDate = start, EndDate = new(2027, 5, 31),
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

    /// <summary>
    /// Sinh tung thang vao ngay 2 thang sau (gio VN) de hoa don cu co han da qua (BR-31). Thang 11 dung gio that,
    /// nen nhom "Unpaid con han" chi dung trong 10 ngay sau khi seed (D-89). Thang da co hoa don thi khong sinh lai.
    /// Tao InvoiceService/PaymentService bang tay (khong lay tu DI) de thay dong ho theo tung thang.
    /// </summary>
    private static async Task GenerateInvoicesAsync(AppDbContext db, ILogger logger, CancellationToken ct)
    {
        for (var month = FirstMonth; month <= November; month = month.AddMonths(1))
        {
            // Thang da co hoa don thi bo qua: khoi dong lai khong tu sinh hoa don cho phong vua import (demo UC12)
            var m = month;
            if (await db.Invoices.AnyAsync(i => i.Month == m, ct)) continue;
            TimeProvider clock = month == November ? TimeProvider.System : FixedAt(month.AddMonths(1).AddDays(1));
            var result = await new InvoiceService(db, clock).GenerateAsync(new GenerateInvoicesRequest(MonthText(month)), ct);
            Check(logger, result.IsSuccess, $"sinh hoa don {MonthText(month)}", result.Title, result.RuleCode);
            db.ChangeTracker.Clear();
        }
    }

    private static async Task AddPaymentsAsync(AppDbContext db, int financeId, ILogger logger, CancellationToken ct)
    {
        var all = await db.Invoices.AsNoTracking().Include(i => i.Room)
            .Where(i => i.Month < November && i.Status != InvoiceStatus.Cancelled && Usage.Keys.Contains(i.Room.RoomNumber))
            .OrderBy(i => i.Month).ThenBy(i => i.ContractId).ToListAsync(ct);
        // Kiem theo tung hoa don: seed dung giua chung thi lan sau ghi tiep cac hoa don con thieu
        var ids = all.Select(i => i.Id).ToList();
        var paid = (await db.Payments.Where(p => ids.Contains(p.InvoiceId)).Select(p => p.InvoiceId).Distinct().ToListAsync(ct)).ToHashSet();

        var payments = new PaymentService(db, TimeProvider.System, new InvoiceService(db, TimeProvider.System));
        foreach (var inv in all.Where(i => !paid.Contains(i.Id)))
        {
            var paidAt = VietnamTime.ToUtcStartOfDay(inv.IssueDate.AddDays(3)).AddHours(10);
            var room = inv.Room.RoomNumber;
            decimal? amount = inv.Month.Month switch
            {
                6 or 7 => inv.TotalAmount,                                          // Paid
                8 when room == "B102" => null,                                     // huy roi sinh lai
                8 => room == "A103" ? Math.Floor(inv.TotalAmount / 2) : inv.TotalAmount,   // A103 PartiallyPaid
                9 => room is "A101" or "A102" ? inv.TotalAmount : null,            // con lai: Unpaid qua han
                10 => room == "B101" ? Math.Floor(inv.TotalAmount / 3) : null,     // B101 PartiallyPaid, con lai qua han
                _ => null,
            };
            if (amount is > 0)
            {
                var result = await payments.AddAsync(inv.Id, new CreatePaymentRequest(amount.Value, room == "A102" ? "BankTransfer" : "Cash",
                    room == "A102" ? $"VCB-{inv.InvoiceNo}" : null, paidAt), financeId, ct);
                Check(logger, result.IsSuccess, $"thanh toan {inv.InvoiceNo}", result.Title, result.RuleCode);
            }
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>1 hoa don da huy (BR-31) va ban sinh lai (so INV-...-2, D-74).</summary>
    private static async Task CancelAndRegenerateAsync(AppDbContext db, ILogger logger, CancellationToken ct)
    {
        var august = new DateOnly(2026, 8, 1);
        var invoices = new InvoiceService(db, FixedAt(new DateOnly(2026, 9, 5)));
        var hasCancelled = await db.Invoices.AnyAsync(i => i.Month == august && i.Room.RoomNumber == "B102" && i.Status == InvoiceStatus.Cancelled, ct);
        if (!hasCancelled)
        {
            var target = await db.Invoices.AsNoTracking()
                .FirstOrDefaultAsync(i => i.Month == august && i.Room.RoomNumber == "B102" && i.PaidAmount == 0, ct);
            if (target is null) return;
            var cancel = await invoices.CancelAsync(target.Id, new CancelInvoiceRequest("Seed demo: wrong water reading, invoice re-issued"), ct);
            Check(logger, cancel.IsSuccess, $"huy {target.InvoiceNo}", cancel.Title, cancel.RuleCode);
            db.ChangeTracker.Clear();
        }
        // Da huy nhung chua sinh lai (lan truoc loi giua chung) thi sinh lai; BR-30 bo qua neu da co
        if (await db.Invoices.AnyAsync(i => i.Month == august && i.Room.RoomNumber == "B102" && i.Status != InvoiceStatus.Cancelled, ct)) return;
        var regenerate = await invoices.GenerateAsync(new GenerateInvoicesRequest(MonthText(august)), ct);
        Check(logger, regenerate.IsSuccess, "sinh lai thang 2026-08", regenerate.Title, regenerate.RuleCode);
        db.ChangeTracker.Clear();
    }

    /// <summary>Ket qua service loi thi ghi log ro buoc va ma rule (review PR #21 diem 2).</summary>
    private static void Check(ILogger logger, bool ok, string step, string? title, string? rule)
    {
        if (!ok) logger.LogWarning("BillingSeed: {Step} that bai: {Rule} {Title}", step, rule, title);
    }

    private static FixedClock FixedAt(DateOnly vnDate) => new(VietnamTime.ToUtcStartOfDay(vnDate).AddHours(9));

    /// <summary>SDT rieng cho tung cu dan: 09 + 8 chu so cuoi lay tu ma SV.</summary>
    private static string PhoneOf(string studentCode) =>
        "09" + new string(studentCode.Where(char.IsDigit).ToArray()).PadLeft(8, '0')[^8..];

    private static string MonthText(DateOnly month) => month.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

    private sealed class FixedClock(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
    }
}

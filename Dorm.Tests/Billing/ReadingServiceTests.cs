using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Billing;

/// <summary>
/// UC09 - BR-18 -> BR-24 tren PostgreSQL that. "Hom nay" co dinh 10/12/2026 (gio VN).
/// Tariff dung chung: dien E-OLD 2025 (3000), E-CUR tu 2026-01-01 (3500); nuoc W-CUR tu 2026-01-01.
/// Moi test tao phong rieng nen khong anh huong nhau.
/// </summary>
public class ReadingServiceTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 5, 0, 0, TimeSpan.Zero));
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    private sealed record Ctx(AppDbContext Db, ReadingService Service, Room Room, Building Building, int StaffId);

    private async Task<Ctx> NewCtxAsync()
    {
        var db = pg.NewContext();
        await SeedLock.WaitAsync();
        try
        {
            await db.Database.MigrateAsync();
            if (!await db.Tariffs.AnyAsync(t => t.Code == "E-CUR"))
            {
                db.Tariffs.AddRange(
                    new Tariff { Code = "E-OLD", UtilityType = UtilityType.Electricity, UnitPrice = 3000, EffectiveFrom = new(2025, 1, 1), EffectiveTo = new(2025, 12, 31) },
                    new Tariff { Code = "E-CUR", UtilityType = UtilityType.Electricity, UnitPrice = 3500, EffectiveFrom = new(2026, 1, 1) },
                    new Tariff { Code = "W-CUR", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = new(2026, 1, 1) });
                foreach (var name in Roles.All)
                    db.Roles.Add(new AppRole(name) { NormalizedName = name.ToUpperInvariant() });
                await db.SaveChangesAsync();
            }
        }
        finally { SeedLock.Release(); }

        var k = Key();
        var building = new Building { Code = $"B{k}", Name = "Test" };
        var room = new Room { Building = building, RoomNumber = "101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000 };
        db.AddRange(building, room);
        await db.SaveChangesAsync();
        var staffId = await UserAsync(db, Roles.MaintenanceStaff);
        return new Ctx(db, new ReadingService(db, Clock), room, building, staffId);
    }

    private static string Key() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private static async Task<int> UserAsync(AppDbContext db, string role, bool active = true)
    {
        var k = Key();
        var user = new AppUser { UserName = $"u{k}@dorm.test", Email = $"u{k}@dorm.test", FullName = $"User {k}", IsActive = active };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var roleId = await db.Roles.Where(r => r.Name == role).Select(r => r.Id).SingleAsync();
        db.UserRoles.Add(new() { UserId = user.Id, RoleId = roleId });
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static CreateReadingRequest Req(Ctx c, string month, decimal? prev, decimal cur,
        string type = "Electricity", DateOnly? date = null)
    {
        var m = DateOnly.ParseExact(month + "-01", "yyyy-MM-dd");
        return new(c.Room.Id, month, type, prev, cur, date ?? m.AddMonths(1).AddDays(-1));
    }

    private static void ShouldFail<T>(BillingResult<T> r, int status, string rule)
    {
        r.IsSuccess.Should().BeFalse();
        r.StatusCode.Should().Be(status);
        r.RuleCode.Should().Be(rule);
    }

    // ---------- BR-18 ----------

    [DockerFact]
    public async Task BR18_uses_tariff_effective_on_first_day_of_month()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var nov2025 = await c.Service.CreateAsync(Req(c, "2025-11", 100, 150), c.StaffId);
        var nov2026 = await c.Service.CreateAsync(Req(c, "2026-11", null, 300), c.StaffId);

        nov2025.Value!.TariffCode.Should().Be("E-OLD");
        nov2026.Value!.TariffCode.Should().Be("E-CUR");
    }

    [DockerFact]
    public async Task BR18_no_tariff_of_same_type_on_first_day_returns_409()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        // Nuoc chi co tariff tu 2026-01-01; tariff dien 2025 khong duoc dung cho nuoc
        var r = await c.Service.CreateAsync(Req(c, "2025-06", 10, 20, "Water"), c.StaffId);

        ShouldFail(r, 409, "BR-18");
    }

    [DockerFact]
    public async Task BR18_used_tariff_cannot_change_unit_price()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await c.Service.CreateAsync(Req(c, "2026-10", 0, 10, "Water"), c.StaffId);
        var water = await c.Db.Tariffs.AsNoTracking().SingleAsync(t => t.Code == "W-CUR");

        var r = await new TariffService(c.Db, Clock).UpdateAsync(water.Id, new UpdateTariffRequest("W-CUR", 16000));

        r.StatusCode.Should().Be(409);
    }

    // ---------- BR-19 ----------

    [DockerFact]
    public async Task BR19_duplicate_room_month_type_returns_409()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        (await c.Service.CreateAsync(Req(c, "2026-10", 100, 150), c.StaffId)).IsSuccess.Should().BeTrue();

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-10", null, 200), c.StaffId), 409, "BR-19");
    }

    [DockerFact]
    public async Task BR19_future_month_returns_400()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        ShouldFail(await c.Service.CreateAsync(Req(c, "2027-01", 0, 10, date: new(2027, 1, 31)), c.StaffId), 400, "BR-19");
    }

    // ---------- BR-20 ----------

    [DockerFact]
    public async Task BR20_current_less_than_previous_returns_400_on_create_and_update()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 150, 100), c.StaffId), 400, "BR-20");

        var ok = await c.Service.CreateAsync(Req(c, "2026-09", 100, 150), c.StaffId);
        ShouldFail(await c.Service.UpdateAsync(ok.Value!.Id, new UpdateReadingRequest(90, new(2026, 9, 30)), c.StaffId), 400, "BR-20");
    }

    [DockerFact]
    public async Task BR20_current_less_than_auto_previous_returns_400()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await c.Service.CreateAsync(Req(c, "2026-09", 100, 150), c.StaffId);

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-10", null, 140), c.StaffId), 400, "BR-20");
    }

    // ---------- BR-21 ----------

    [DockerFact]
    public async Task BR21_previous_is_filled_from_latest_reading()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await c.Service.CreateAsync(Req(c, "2026-09", 1250, 1400), c.StaffId);

        var oct = await c.Service.CreateAsync(Req(c, "2026-10", null, 1520), c.StaffId);

        oct.Value!.PreviousReading.Should().Be(1400);
        oct.Value.Consumption.Should().Be(120);
    }

    [DockerFact]
    public async Task BR21_first_reading_requires_previous()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", null, 100), c.StaffId), 400, "BR-21");
    }

    [DockerFact]
    public async Task BR21_previous_different_from_latest_current_returns_400()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await c.Service.CreateAsync(Req(c, "2026-09", 100, 150), c.StaffId);

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-10", 140, 200), c.StaffId), 400, "BR-21");
    }

    [DockerFact]
    public async Task BR21_cannot_insert_month_older_than_latest_or_edit_when_next_month_exists()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var sep = await c.Service.CreateAsync(Req(c, "2026-09", 100, 150), c.StaffId);
        await c.Service.CreateAsync(Req(c, "2026-10", null, 200), c.StaffId);

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-08", 50, 100), c.StaffId), 409, "BR-21");
        ShouldFail(await c.Service.UpdateAsync(sep.Value!.Id, new UpdateReadingRequest(160, new(2026, 9, 30)), c.StaffId), 409, "BR-21");
    }

    // ---------- BR-22 ----------

    [DockerFact]
    public async Task BR22_reader_must_be_active_staff_or_admin()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var resident = await UserAsync(c.Db, Roles.Resident);
        var inactiveStaff = await UserAsync(c.Db, Roles.MaintenanceStaff, active: false);
        var admin = await UserAsync(c.Db, Roles.DormitoryAdmin);

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 0, 10), resident), 409, "BR-22");
        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 0, 10), inactiveStaff), 409, "BR-22");
        (await c.Service.CreateAsync(Req(c, "2026-09", 0, 10), admin)).IsSuccess.Should().BeTrue();
    }

    [DockerFact]
    public async Task BR22_reading_date_must_be_in_month_or_first_5_days_of_next_month()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 0, 10, date: new(2026, 8, 31)), c.StaffId), 400, "BR-22");
        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 0, 10, date: new(2026, 10, 6)), c.StaffId), 400, "BR-22");
        (await c.Service.CreateAsync(Req(c, "2026-09", 0, 10, date: new(2026, 10, 5)), c.StaffId)).IsSuccess.Should().BeTrue();
    }

    [DockerFact]
    public async Task BR22_reading_date_after_today_returns_400()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        // Hom nay 10/12/2026 (gio VN): thang 12 chua ket thuc, ngay 28/12 la tuong lai
        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-12", 0, 10, date: new(2026, 12, 28)), c.StaffId), 400, "BR-22");
        (await c.Service.CreateAsync(Req(c, "2026-12", 0, 10, date: new(2026, 12, 10)), c.StaffId)).IsSuccess.Should().BeTrue();
    }

    [DockerFact]
    public async Task BR22_update_with_reading_date_after_today_returns_400()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var dec = await c.Service.CreateAsync(Req(c, "2026-12", 0, 10, date: new(2026, 12, 9)), c.StaffId);

        ShouldFail(await c.Service.UpdateAsync(dec.Value!.Id, new UpdateReadingRequest(12, new(2026, 12, 11)), c.StaffId), 400, "BR-22");
    }

    [DockerTheory]
    [InlineData(16, 59, false)] // UTC 11/12 16:59 = VN 23:59 ngay 11 -> ngay 12 la tuong lai
    [InlineData(17, 0, true)]   // UTC 11/12 17:00 = VN 00:00 ngay 12 -> ngay 12 hop le
    public async Task BR22_today_uses_vietnam_time_around_midnight(int utcHour, int utcMinute, bool ok)
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 11, utcHour, utcMinute, 0, TimeSpan.Zero));
        var service = new ReadingService(c.Db, clock);

        var result = await service.CreateAsync(Req(c, "2026-12", 0, 10, date: new(2026, 12, 12)), c.StaffId);

        if (ok) result.IsSuccess.Should().BeTrue();
        else ShouldFail(result, 400, "BR-22");
    }

    [DockerFact]
    public async Task Update_keeps_original_reader()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var admin = await UserAsync(c.Db, Roles.DormitoryAdmin);
        var created = await c.Service.CreateAsync(Req(c, "2026-11", 0, 10), c.StaffId);

        var updated = await c.Service.UpdateAsync(created.Value!.Id, new UpdateReadingRequest(12, new(2026, 11, 30)), admin);

        updated.IsSuccess.Should().BeTrue();
        (await c.Db.UtilityReadings.AsNoTracking().SingleAsync(r => r.Id == created.Value.Id)).ReaderId.Should().Be(c.StaffId);
    }

    // ---------- BR-23 ----------

    [DockerFact]
    public async Task BR23_reading_is_locked_by_active_invoice_but_not_by_cancelled_one()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var reading = await c.Service.CreateAsync(Req(c, "2026-10", 100, 150), c.StaffId);
        var invoice = await AddInvoiceAsync(c, new DateOnly(2026, 10, 1));

        ShouldFail(await c.Service.UpdateAsync(reading.Value!.Id, new UpdateReadingRequest(160, new(2026, 10, 31)), c.StaffId), 409, "BR-23");
        (await c.Service.GetAsync(reading.Value.Id))!.IsLocked.Should().BeTrue();

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelReason = "test";
        await c.Db.SaveChangesAsync();

        (await c.Service.UpdateAsync(reading.Value.Id, new UpdateReadingRequest(160, new(2026, 10, 31)), c.StaffId))
            .Value!.CurrentReading.Should().Be(160);
    }

    // ---------- BR-24 ----------

    [DockerFact]
    public async Task BR24_inactive_room_or_building_returns_409()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        c.Room.IsActive = false;
        await c.Db.SaveChangesAsync();
        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 0, 10), c.StaffId), 409, "BR-24");

        c.Room.IsActive = true;
        c.Building.IsActive = false;
        await c.Db.SaveChangesAsync();
        ShouldFail(await c.Service.CreateAsync(Req(c, "2026-09", 0, 10), c.StaffId), 409, "BR-24");
    }

    // ---------- List ----------

    [DockerFact]
    public async Task List_filters_by_room_month_type_and_pages()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await c.Service.CreateAsync(Req(c, "2026-09", 100, 150), c.StaffId);
        await c.Service.CreateAsync(Req(c, "2026-10", null, 200), c.StaffId);
        await c.Service.CreateAsync(Req(c, "2026-10", 10, 12, "Water"), c.StaffId);

        var byRoom = await c.Service.ListAsync(new ReadingListQuery { RoomId = c.Room.Id, PageSize = 2 });
        byRoom.TotalCount.Should().Be(3);
        byRoom.Items.Should().HaveCount(2);
        byRoom.Items[0].Month.Should().Be("2026-10");

        var oct = await c.Service.ListAsync(new ReadingListQuery { RoomId = c.Room.Id, Month = "2026-10", UtilityType = "water" });
        oct.Items.Should().ContainSingle().Which.CurrentReading.Should().Be(12);

        // "_" va "%" duoc escape: khong con la ky tu dai dien cua ILIKE
        (await c.Service.ListAsync(new ReadingListQuery { RoomId = c.Room.Id, Search = "1_1" })).TotalCount.Should().Be(0);
        (await c.Service.ListAsync(new ReadingListQuery { RoomId = c.Room.Id, Search = "%" })).TotalCount.Should().Be(0);
        (await c.Service.ListAsync(new ReadingListQuery { RoomId = c.Room.Id, Search = "101" })).TotalCount.Should().Be(3);
    }

    private static async Task<Invoice> AddInvoiceAsync(Ctx c, DateOnly month)
    {
        var k = Key();
        var user = new AppUser { UserName = $"r{k}@dorm.test", Email = $"r{k}@dorm.test", FullName = "Resident" };
        var bed = new Bed { RoomId = c.Room.Id, BedCode = $"B{k}"[..6] };
        var resident = new Resident
        {
            User = user, StudentCode = $"S{k}", FullName = "Resident", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = $"s{k}@dorm.test", Status = ResidentStatus.Approved,
        };
        var contract = new Contract { Resident = resident, Bed = bed, StartDate = month, EndDate = month.AddMonths(6), MonthlyRent = 1_200_000 };
        c.Db.AddRange(user, bed, resident, contract);
        await c.Db.SaveChangesAsync();
        var invoice = new Invoice
        {
            InvoiceNo = $"INV-{k}", ContractId = contract.Id, ResidentId = resident.Id, RoomId = c.Room.Id,
            Month = month, IssueDate = month.AddMonths(1), DueDate = month.AddMonths(1).AddDays(10), TotalAmount = 1_200_000,
        };
        c.Db.Invoices.Add(invoice);
        await c.Db.SaveChangesAsync();
        return invoice;
    }
}

/// <summary>Query danh sach theo docs/CRUD-PATTERN.md (D-53): gia tri la -> 400.</summary>
public class ReadingListQueryValidatorTests
{
    private readonly Dorm.Application.Modules.Billing.Validators.ReadingListQueryValidator _validator = new();

    [Theory]
    [InlineData(null, null)]
    [InlineData("month", "desc")]
    [InlineData("readingDate", "asc")]
    [InlineData("ROOM", "DESC")]
    public void Accepts_whitelisted_sort_and_order(string? sort, string? order) =>
        _validator.Validate(new ReadingListQuery { Sort = sort, Order = order ?? "asc" }).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("tariffId", "asc")]
    [InlineData("Id; DROP TABLE", "asc")]
    [InlineData("month", "up")]
    public void Rejects_unknown_sort_or_order(string sort, string order) =>
        _validator.Validate(new ReadingListQuery { Sort = sort, Order = order }).IsValid.Should().BeFalse();

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Rejects_bad_paging(int page, int pageSize) =>
        _validator.Validate(new ReadingListQuery { Page = page, PageSize = pageSize }).IsValid.Should().BeFalse();

    [Fact]
    public void Rejects_bad_month_and_type() =>
        _validator.Validate(new ReadingListQuery { Month = "11/2026", UtilityType = "5" }).Errors.Should().HaveCount(2);
}

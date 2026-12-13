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

/// <summary>UC12 - Sinh hoa don. BR-25 -> BR-31, kiem tay phong A101 thang 11/2026.</summary>
public class InvoiceGenerationTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    // Hom nay 10/12/2026 (gio VN) -> thang 11/2026 da ket thuc
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 5, 0, 0, TimeSpan.Zero));
    private static readonly DateOnly Nov = new(2026, 11, 1);
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    private sealed record Ctx(AppDbContext Db, InvoiceService Service, int StaffId, int ElectricityTariffId, int WaterTariffId);

    private async Task<Ctx> NewCtxAsync()
    {
        var db = pg.NewContext();
        await SeedLock.WaitAsync();
        try
        {
            await db.Database.MigrateAsync();
            if (!await db.Tariffs.AnyAsync(t => t.Code == "E-3000"))
            {
                db.Tariffs.AddRange(
                    new Tariff { Code = "E-3000", UtilityType = UtilityType.Electricity, UnitPrice = 3000, EffectiveFrom = new(2026, 1, 1) },
                    new Tariff { Code = "W-15000", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = new(2026, 1, 1) });
                foreach (var name in Roles.All)
                    db.Roles.Add(new AppRole(name) { NormalizedName = name.ToUpperInvariant() });
                await db.SaveChangesAsync();
            }
        }
        finally { SeedLock.Release(); }

        var k = Key();
        var staff = new AppUser { UserName = $"st{k}@dorm.test", Email = $"st{k}@dorm.test", FullName = "Staff", IsActive = true };
        db.Users.Add(staff);
        await db.SaveChangesAsync();
        var e = await db.Tariffs.Where(t => t.Code == "E-3000").Select(t => t.Id).SingleAsync();
        var w = await db.Tariffs.Where(t => t.Code == "W-15000").Select(t => t.Id).SingleAsync();
        return new Ctx(db, new InvoiceService(db, Clock), staff.Id, e, w);
    }

    private static string Key() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    private static async Task<Room> RoomAsync(Ctx c)
    {
        var building = new Building { Code = $"B{Key()}", Name = "Test" };
        var room = new Room { Building = building, RoomNumber = "A101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000 };
        c.Db.AddRange(building, room);
        await c.Db.SaveChangesAsync();
        return room;
    }

    private static async Task<Contract> ContractAsync(Ctx c, Room room, DateOnly start, DateOnly end,
        ContractStatus status = ContractStatus.Active, DateOnly? terminatedAt = null)
    {
        var k = Key();
        var user = new AppUser { UserName = $"r{k}@dorm.test", Email = $"r{k}@dorm.test", FullName = $"Resident {k}" };
        var resident = new Resident
        {
            User = user, StudentCode = $"S{k}", FullName = $"Resident {k}", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = $"s{k}@dorm.test", Status = ResidentStatus.Approved,
        };
        var bed = new Bed { RoomId = room.Id, BedCode = $"B{k}"[..6] };
        var contract = new Contract
        {
            Resident = resident, Bed = bed, StartDate = start, EndDate = end, MonthlyRent = 1_200_000,
            Status = status, TerminatedAt = terminatedAt, TerminationReason = terminatedAt is null ? null : "test",
        };
        c.Db.AddRange(user, resident, bed, contract);
        await c.Db.SaveChangesAsync();
        return contract;
    }

    private static async Task ReadingAsync(Ctx c, Room room, UtilityType type, decimal previous, decimal current)
    {
        c.Db.UtilityReadings.Add(new UtilityReading
        {
            RoomId = room.Id, Month = Nov, UtilityType = type, PreviousReading = previous, CurrentReading = current,
            TariffId = type == UtilityType.Electricity ? c.ElectricityTariffId : c.WaterTariffId,
            ReaderId = c.StaffId, ReadingDate = new(2026, 11, 30),
        });
        await c.Db.SaveChangesAsync();
    }

    private static Task<List<Invoice>> InvoicesAsync(Ctx c, Room room) =>
        c.Db.Invoices.AsNoTracking().Include(i => i.Lines)
            .Where(i => i.RoomId == room.Id).OrderBy(i => i.ContractId).ToListAsync();

    [DockerFact]
    public async Task Manual_check_room_A101_november_2026()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        var x = await ContractAsync(c, room, new(2026, 9, 1), new(2027, 6, 30));
        var y = await ContractAsync(c, room, new(2026, 11, 16), new(2027, 6, 30));
        await ReadingAsync(c, room, UtilityType.Electricity, 1250, 1400);   // 150 kWh x 3.000 = 450.000
        await ReadingAsync(c, room, UtilityType.Water, 300, 318);           // 18 m3 x 15.000 = 270.000

        var result = await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"));

        result.IsSuccess.Should().BeTrue();
        var invoices = await InvoicesAsync(c, room);
        invoices.Should().HaveCount(2);

        var invX = invoices.Single(i => i.ContractId == x.Id);
        invX.Lines.Single(l => l.LineType == InvoiceLineType.Rent).Amount.Should().Be(1_200_000);
        invX.Lines.Single(l => l.LineType == InvoiceLineType.Electricity).Amount.Should().Be(300_000);
        invX.Lines.Single(l => l.LineType == InvoiceLineType.Water).Amount.Should().Be(180_000);
        invX.TotalAmount.Should().Be(1_680_000);

        var invY = invoices.Single(i => i.ContractId == y.Id);
        invY.Lines.Single(l => l.LineType == InvoiceLineType.Rent).Amount.Should().Be(600_000);
        invY.Lines.Single(l => l.LineType == InvoiceLineType.Electricity).Amount.Should().Be(150_000);
        invY.Lines.Single(l => l.LineType == InvoiceLineType.Water).Amount.Should().Be(90_000);
        invY.TotalAmount.Should().Be(840_000);

        // BR-31: ngay lap = hom nay, han = +10 ngay
        invX.IssueDate.Should().Be(new DateOnly(2026, 12, 10));
        invX.DueDate.Should().Be(new DateOnly(2026, 12, 20));
        invX.Status.Should().Be(InvoiceStatus.Unpaid);
        invX.PaidAmount.Should().Be(0);
    }

    [DockerFact]
    public async Task BR25_current_month_is_rejected()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-12"));

        result.StatusCode.Should().Be(400);
        result.RuleCode.Should().Be("BR-25");
    }

    [DockerFact]
    public async Task BR28_remainder_goes_to_smallest_contract_id()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        var first = await ContractAsync(c, room, new(2026, 10, 1), new(2027, 6, 30));      // 30 ngay
        var second = await ContractAsync(c, room, new(2026, 11, 15), new(2027, 6, 30));    // 16 ngay
        await ReadingAsync(c, room, UtilityType.Electricity, 0, 1);   // 3.000 d chia 30/46 va 16/46
        await ReadingAsync(c, room, UtilityType.Water, 0, 0);

        (await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"))).IsSuccess.Should().BeTrue();

        var invoices = await InvoicesAsync(c, room);
        decimal Electricity(int contractId) =>
            invoices.Single(i => i.ContractId == contractId).Lines.Single(l => l.LineType == InvoiceLineType.Electricity).Amount;
        // floor(1956.52) = 1956, floor(1043.47) = 1043, le 1 d -> hop dong nho nhat
        Electricity(first.Id).Should().Be(1957);
        Electricity(second.Id).Should().Be(1043);
        (Electricity(first.Id) + Electricity(second.Id)).Should().Be(3000);
    }

    [DockerFact]
    public async Task BR29_missing_readings_and_vacant_rooms_are_reported_not_billed()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var noWater = await RoomAsync(c);
        await ContractAsync(c, noWater, new(2026, 10, 1), new(2027, 6, 30));
        await ReadingAsync(c, noWater, UtilityType.Electricity, 0, 10);
        var empty = await RoomAsync(c);
        await ReadingAsync(c, empty, UtilityType.Electricity, 0, 5);
        await ReadingAsync(c, empty, UtilityType.Water, 0, 0);

        var result = (await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"))).Value!;

        result.Missing.Should().ContainSingle(m => m.RoomId == noWater.Id)
            .Which.MissingTypes.Should().Equal("Water");
        result.Vacant.Should().ContainSingle(v => v.RoomId == empty.Id)
            .Which.ElectricityConsumption.Should().Be(5);
        (await InvoicesAsync(c, noWater)).Should().BeEmpty();
        (await InvoicesAsync(c, empty)).Should().BeEmpty();
    }

    [DockerFact]
    public async Task BR30_generating_twice_does_not_duplicate()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        await ContractAsync(c, room, new(2026, 10, 1), new(2027, 6, 30));
        await ReadingAsync(c, room, UtilityType.Electricity, 0, 10);
        await ReadingAsync(c, room, UtilityType.Water, 0, 1);

        var first = (await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"))).Value!;
        var second = (await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"))).Value!;

        first.Created.Should().Contain(i => i.RoomId == room.Id);
        second.Created.Should().NotContain(i => i.RoomId == room.Id);
        second.Skipped.Should().BeGreaterThan(0);
        (await InvoicesAsync(c, room)).Should().ContainSingle();
    }

    [DockerFact]
    public async Task BR30_cancelled_invoice_is_regenerated_with_new_number()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        await ContractAsync(c, room, new(2026, 10, 1), new(2027, 6, 30));
        await ReadingAsync(c, room, UtilityType.Electricity, 0, 10);
        await ReadingAsync(c, room, UtilityType.Water, 0, 1);
        await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"));
        var old = (await InvoicesAsync(c, room)).Single();
        await c.Db.Invoices.Where(i => i.Id == old.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatus.Cancelled).SetProperty(i => i.CancelReason, "test"));

        await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"));

        var all = await InvoicesAsync(c, room);
        all.Should().HaveCount(2);
        all.Single(i => i.Status != InvoiceStatus.Cancelled).InvoiceNo.Should().Be(old.InvoiceNo + "-2");
    }

    [DockerFact]
    public async Task BR28_regenerating_after_cancel_keeps_room_total_exact()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        var first = await ContractAsync(c, room, new(2026, 10, 1), new(2027, 6, 30));      // 30 ngay, nhan phan le
        var second = await ContractAsync(c, room, new(2026, 11, 15), new(2027, 6, 30));    // 16 ngay
        await ReadingAsync(c, room, UtilityType.Electricity, 0, 1);   // 3.000 d -> 1.957 + 1.043
        await ReadingAsync(c, room, UtilityType.Water, 0, 0);
        await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"));

        async Task<decimal> RoomElectricityAsync() => (await InvoicesAsync(c, room))
            .Where(i => i.Status != InvoiceStatus.Cancelled)
            .Sum(i => i.Lines.Single(l => l.LineType == InvoiceLineType.Electricity).Amount);

        // Huy hoa don cua hop dong lon hon roi sinh lai: hop dong nho van giu phan le, khong mat 1 d
        foreach (var contract in new[] { second, first })
        {
            await c.Db.Invoices.Where(i => i.ContractId == contract.Id && i.Status != InvoiceStatus.Cancelled)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatus.Cancelled).SetProperty(i => i.CancelReason, "test"));
            var result = (await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"))).Value!;

            result.Created.Should().ContainSingle(i => i.ContractId == contract.Id);
            (await RoomElectricityAsync()).Should().Be(3000);
        }
    }

    [DockerFact]
    public async Task BR30_concurrent_generation_never_duplicates_invoices()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        for (var i = 0; i < 3; i++) await ContractAsync(c, room, new(2026, 10, 1), new(2027, 6, 30));
        await ReadingAsync(c, room, UtilityType.Electricity, 0, 10);
        await ReadingAsync(c, room, UtilityType.Water, 0, 1);
        await using var db2 = pg.NewContext();
        await using var db3 = pg.NewContext();

        var results = await Task.WhenAll(
            c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11")),
            new InvoiceService(db2, Clock).GenerateAsync(new GenerateInvoicesRequest("2026-11")),
            new InvoiceService(db3, Clock).GenerateAsync(new GenerateInvoicesRequest("2026-11")));

        // Lan nao den sau: hoac bo qua (Skipped) hoac dung unique index -> 409 BR-30; khong bao gio trung hoa don
        results.Should().OnlyContain(r => r.IsSuccess || (r.StatusCode == 409 && r.RuleCode == "BR-30"));
        (await InvoicesAsync(c, room)).Should().HaveCount(3)
            .And.OnlyHaveUniqueItems(i => i.ContractId);
    }

    [DockerFact]
    public async Task BR25_contracts_without_days_in_month_are_not_billed()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var room = await RoomAsync(c);
        var stays = await ContractAsync(c, room, new(2026, 10, 1), new(2027, 6, 30));
        await ContractAsync(c, room, new(2026, 12, 1), new(2027, 6, 30));                                       // bat dau sau thang 11
        await ContractAsync(c, room, new(2026, 6, 1), new(2027, 6, 30), ContractStatus.Terminated, new(2026, 10, 20)); // cham dut truoc thang 11
        await ReadingAsync(c, room, UtilityType.Electricity, 0, 10);
        await ReadingAsync(c, room, UtilityType.Water, 0, 1);

        await c.Service.GenerateAsync(new GenerateInvoicesRequest("2026-11"));

        (await InvoicesAsync(c, room)).Should().ContainSingle().Which.ContractId.Should().Be(stays.Id);
    }

    [Theory]
    [InlineData("2026-09-01", "2027-06-30", "Active", null, 30)]
    [InlineData("2026-11-16", "2027-06-30", "Active", null, 15)]
    [InlineData("2026-06-01", "2026-11-10", "Active", null, 10)]
    [InlineData("2026-06-01", "2027-06-30", "Terminated", "2026-11-20", 20)]
    [InlineData("2026-06-01", "2027-06-30", "Terminated", "2026-10-31", 0)]
    [InlineData("2026-12-01", "2027-06-30", "Active", null, 0)]
    public void BR26_days_in_month(string start, string end, string status, string? terminatedAt, int expected)
    {
        var contract = new Contract
        {
            StartDate = DateOnly.Parse(start), EndDate = DateOnly.Parse(end), Status = Enum.Parse<ContractStatus>(status),
            TerminatedAt = terminatedAt is null ? null : DateOnly.Parse(terminatedAt),
        };

        InvoiceService.DaysIn(contract, Nov, new DateOnly(2026, 11, 30)).Should().Be(expected);
    }
}

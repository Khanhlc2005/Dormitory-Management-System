using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Tests.Billing;

/// <summary>Rang buoc DB cua bang Billing (PR #3), chay tren PostgreSQL that.</summary>
public class BillingConstraintTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly Nov = new(2026, 11, 1);

    /// <summary>Tao du lieu nen: 1 phong, 1 tariff dien, 1 user ghi chi so, 1 hop dong. Moi lan dung ma khac nhau.</summary>
    private async Task<(AppDbContext Db, Room Room, Tariff Tariff, AppUser User, Contract Contract)> SeedAsync()
    {
        var db = pg.NewContext();
        await db.Database.MigrateAsync();
        var k = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var user = new AppUser { UserName = $"u{k}@dorm.test", Email = $"u{k}@dorm.test", FullName = "Test", StaffCode = null };
        var building = new Building { Code = $"B{k}", Name = "Test" };
        var room = new Room { Building = building, RoomNumber = "101", Floor = 1, Capacity = 2, MonthlyRentPerBed = 1_200_000 };
        var bed = new Bed { Room = room, BedCode = "A" };
        var resident = new Resident
        {
            User = user, StudentCode = $"S{k}", FullName = "Test", DateOfBirth = new DateOnly(2005, 1, 1),
            Phone = "0900000000", Email = $"r{k}@dorm.test", Status = ResidentStatus.Approved,
        };
        var contract = new Contract
        {
            Resident = resident, Bed = bed, StartDate = Nov, EndDate = Nov.AddMonths(6), MonthlyRent = 1_200_000,
        };
        var tariff = new Tariff { Code = $"E{k}", UtilityType = UtilityType.Electricity, UnitPrice = 3000, EffectiveFrom = new DateOnly(2000, 1, 1), EffectiveTo = new DateOnly(2000, 1, 2) };
        db.AddRange(user, building, room, bed, resident, contract, tariff);
        await db.SaveChangesAsync();
        return (db, room, tariff, user, contract);
    }

    private static UtilityReading Reading(Room room, Tariff tariff, AppUser user, decimal prev, decimal cur) => new()
    {
        RoomId = room.Id, Month = Nov, UtilityType = UtilityType.Electricity, PreviousReading = prev, CurrentReading = cur,
        TariffId = tariff.Id, ReaderId = user.Id, ReadingDate = new DateOnly(2026, 11, 30),
    };

    private static async Task<string> SqlStateOf(Func<Task> act)
    {
        var ex = await act.Should().ThrowAsync<DbUpdateException>();
        return ex.Which.InnerException.Should().BeOfType<PostgresException>().Which.SqlState;
    }

    [DockerFact]
    public async Task BR19_duplicate_room_month_type_is_rejected()
    {
        var (db, room, tariff, user, _) = await SeedAsync();
        await using var _db = db;
        db.UtilityReadings.Add(Reading(room, tariff, user, 100, 150));
        await db.SaveChangesAsync();

        db.UtilityReadings.Add(Reading(room, tariff, user, 150, 200));

        (await SqlStateOf(() => db.SaveChangesAsync())).Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [DockerFact]
    public async Task BR20_current_less_than_previous_is_rejected()
    {
        var (db, room, tariff, user, _) = await SeedAsync();
        await using var _db = db;
        db.UtilityReadings.Add(Reading(room, tariff, user, 150, 100));

        (await SqlStateOf(() => db.SaveChangesAsync())).Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [DockerFact]
    public async Task Consumption_is_computed_by_database()
    {
        var (db, room, tariff, user, _) = await SeedAsync();
        await using var _db = db;
        var reading = Reading(room, tariff, user, 1250, 1400);
        db.UtilityReadings.Add(reading);
        await db.SaveChangesAsync();

        await using var check = pg.NewContext();
        (await check.UtilityReadings.SingleAsync(r => r.Id == reading.Id)).Consumption.Should().Be(150);
    }

    [DockerFact]
    public async Task BR34_bank_transfer_without_reference_is_rejected()
    {
        var (db, room, _, user, contract) = await SeedAsync();
        await using var _db = db;
        var invoice = new Invoice
        {
            InvoiceNo = $"INV-{Guid.NewGuid():N}"[..30], ContractId = contract.Id, ResidentId = contract.ResidentId, RoomId = room.Id,
            Month = Nov, IssueDate = new DateOnly(2026, 12, 1), DueDate = new DateOnly(2026, 12, 11), TotalAmount = 1_200_000,
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        db.Payments.Add(new Payment
        {
            InvoiceId = invoice.Id, Amount = 100_000, PaidAt = DateTime.UtcNow, Method = PaymentMethod.BankTransfer,
            ReferenceNo = null, RecordedBy = user.Id,
        });

        (await SqlStateOf(() => db.SaveChangesAsync())).Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [DockerFact]
    public async Task BR30_two_active_invoices_for_same_contract_month_are_rejected_but_cancelled_one_is_allowed()
    {
        var (db, room, _, _, contract) = await SeedAsync();
        await using var _db = db;
        Invoice New(InvoiceStatus status) => new()
        {
            InvoiceNo = $"INV-{Guid.NewGuid():N}"[..30], ContractId = contract.Id, ResidentId = contract.ResidentId, RoomId = room.Id,
            Month = Nov, IssueDate = new DateOnly(2026, 12, 1), DueDate = new DateOnly(2026, 12, 11), TotalAmount = 1_200_000,
            Status = status, CancelReason = status == InvoiceStatus.Cancelled ? "test" : null,
        };
        db.Invoices.Add(New(InvoiceStatus.Cancelled));
        db.Invoices.Add(New(InvoiceStatus.Unpaid));
        await db.SaveChangesAsync();

        db.Invoices.Add(New(InvoiceStatus.Unpaid));

        (await SqlStateOf(() => db.SaveChangesAsync())).Should().Be(PostgresErrorCodes.UniqueViolation);
    }
}

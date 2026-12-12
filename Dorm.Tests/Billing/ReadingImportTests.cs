using System.Text;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Billing.Xml;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Billing;

/// <summary>UC10 - Import XML: Schema -> Business -> 1 transaction (all-or-nothing).</summary>
public class ReadingImportTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 5, 0, 0, TimeSpan.Zero));
    private static readonly SemaphoreSlim SeedLock = new(1, 1);
    private static int _staffNo = 100;

    private static readonly Lazy<ReadingXmlSchema> Schema = new(() =>
    {
        using var xsd = typeof(Program).Assembly.GetManifestResourceStream("Dorm.Api.Schemas.UtilityReadings.xsd")!;
        return ReadingXmlSchema.Load(xsd);
    });

    private sealed record Ctx(AppDbContext Db, ReadingImportService Service, string BuildingCode, string StaffCode, int Room101Id);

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
                    new Tariff { Code = "E-CUR", UtilityType = UtilityType.Electricity, UnitPrice = 3500, EffectiveFrom = new(2026, 1, 1) },
                    new Tariff { Code = "W-CUR", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = new(2026, 1, 1) });
                foreach (var name in Roles.All)
                    db.Roles.Add(new AppRole(name) { NormalizedName = name.ToUpperInvariant() });
                await db.SaveChangesAsync();
            }
        }
        finally { SeedLock.Release(); }

        var k = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var building = new Building { Code = $"B{k}", Name = "Test" };
        db.AddRange(building,
            new Room { Building = building, RoomNumber = "101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000 },
            new Room { Building = building, RoomNumber = "102", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000 });

        var staffCode = $"ST{Interlocked.Increment(ref _staffNo)}";
        var user = new AppUser { UserName = $"s{k}@dorm.test", Email = $"s{k}@dorm.test", FullName = $"Staff {k}", StaffCode = staffCode, IsActive = true };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var roleId = await db.Roles.Where(r => r.Name == Roles.MaintenanceStaff).Select(r => r.Id).SingleAsync();
        db.UserRoles.Add(new() { UserId = user.Id, RoleId = roleId });
        await db.SaveChangesAsync();

        var room101 = await db.Rooms.Where(r => r.BuildingId == building.Id && r.RoomNumber == "101").Select(r => r.Id).SingleAsync();
        return new Ctx(db, new ReadingImportService(db, new ReadingService(db, Clock), Schema.Value), building.Code, staffCode, room101);
    }

    private static string Reading(string building, string room, string month, string type, string prev, string cur,
        string staff, string tariff = "", string price = "", string date = "") =>
        $"""
          <Reading>
            <BuildingCode>{building}</BuildingCode>
            <RoomNumber>{room}</RoomNumber>
            <Month>{month}</Month>
            <UtilityType>{type}</UtilityType>
            <PreviousReading>{prev}</PreviousReading>
            <CurrentReading>{cur}</CurrentReading>
            <Tariff code="{(tariff == "" ? (type == "Water" ? "W-CUR" : "E-CUR") : tariff)}" unitPrice="{(price == "" ? (type == "Water" ? "15000" : "3500") : price)}"/>
            <Reader staffCode="{staff}"/>
            <ReadingDate>{(date == "" ? month + "-28" : date)}</ReadingDate>
          </Reading>
        """;

    private static Stream Batch(params string[] readings) => new MemoryStream(Encoding.UTF8.GetBytes(
        $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <UtilityReadingBatch xmlns="urn:ssi05:utility-readings:v1" exportedAt="2026-12-01T08:00:00Z">
        {string.Join("\n", readings)}
        </UtilityReadingBatch>
        """));

    private static Task<int> CountAsync(Ctx c) =>
        c.Db.UtilityReadings.CountAsync(r => r.Room.Building.Code == c.BuildingCode);

    [DockerFact]
    public async Task Valid_file_imports_all_rows_with_source_XmlImport()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "150", c.StaffCode),
            Reading(c.BuildingCode, "101", "2026-10", "Water", "10", "12.5", c.StaffCode),
            Reading(c.BuildingCode, "102", "2026-10", "Electricity", "0", "80", c.StaffCode)));

        result.IsSuccess.Should().BeTrue();
        result.Imported.Should().Be(3);
        (await c.Db.UtilityReadings.Where(r => r.Room.Building.Code == c.BuildingCode).Select(r => r.Source).ToListAsync())
            .Should().HaveCount(3).And.OnlyContain(s => s == ReadingSource.XmlImport);
    }

    [DockerFact]
    public async Task File_may_chain_consecutive_months_of_the_same_room()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        // Thang 11 dung truoc thang 10 trong file: van ghi theo thu tu thang (BR-21)
        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "101", "2026-11", "Electricity", "150", "190", c.StaffCode),
            Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "150", c.StaffCode)));

        result.IsSuccess.Should().BeTrue();
        result.Imported.Should().Be(2);
    }

    [DockerFact]
    public async Task Schema_errors_are_collected_with_line_and_nothing_is_written()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "101", "11/2026", "Electricity", "100", "150", c.StaffCode),
            Reading(c.BuildingCode, "102", "2026-10", "Gas", "0", "-5", c.StaffCode)));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().HaveCountGreaterThanOrEqualTo(3).And.OnlyContain(e => e.Stage == "Schema" && e.Line > 0);
        result.Errors.Should().Contain(e => e.Path != null && e.Path.StartsWith("/UtilityReadingBatch/Reading[2]"));
        (await CountAsync(c)).Should().Be(0);
    }

    [DockerFact]
    public async Task Duplicate_key_in_file_is_rejected_by_xsd_unique()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var row = Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "150", c.StaffCode);

        var result = await c.Service.ImportAsync(Batch(row, row));

        result.Errors.Should().ContainSingle().Which.Stage.Should().Be("Schema");
    }

    [DockerFact]
    public async Task Dtd_is_prohibited()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var xml = """
            <?xml version="1.0"?>
            <!DOCTYPE x [ <!ENTITY a "aaaaaaaa"> ]>
            <UtilityReadingBatch xmlns="urn:ssi05:utility-readings:v1">&a;</UtilityReadingBatch>
            """;

        var result = await c.Service.ImportAsync(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        result.Errors.Should().ContainSingle().Which.Stage.Should().Be("Schema");
    }

    [DockerFact]
    public async Task Wrong_namespace_is_a_schema_error()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var xml = """<?xml version="1.0"?><UtilityReadingBatch xmlns="urn:other"><Reading/></UtilityReadingBatch>""";

        var result = await c.Service.ImportAsync(new MemoryStream(Encoding.UTF8.GetBytes(xml)));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e.Stage == "Schema");
    }

    [DockerFact]
    public async Task File_over_1MB_is_rejected()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.ImportAsync(new MemoryStream(new byte[ReadingImportService.MaxBytes + 1]));

        result.Errors.Should().ContainSingle().Which.Stage.Should().Be("File");
    }

    [DockerFact]
    public async Task BR20_business_error_rolls_back_valid_rows()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "150", c.StaffCode),
            Reading(c.BuildingCode, "102", "2026-10", "Electricity", "90", "80", c.StaffCode)));

        result.IsSuccess.Should().BeFalse();
        var error = result.Errors.Should().ContainSingle().Subject;
        error.Stage.Should().Be("Business");
        error.RuleCode.Should().Be("BR-20");
        error.Path.Should().Be("/UtilityReadingBatch/Reading[2]");
        error.Line.Should().BeGreaterThan(0);
        (await CountAsync(c)).Should().Be(0);
    }

    [DockerFact]
    public async Task Business_errors_cover_unknown_room_staff_and_tariff_mismatch()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "999", "2026-10", "Electricity", "0", "10", c.StaffCode),
            Reading(c.BuildingCode, "101", "2026-10", "Electricity", "0", "10", "ST999"),
            Reading(c.BuildingCode, "102", "2026-10", "Water", "0", "10", c.StaffCode, price: "9000")));

        result.Errors.Should().HaveCount(3).And.OnlyContain(e => e.Stage == "Business");
        result.Errors.Select(e => e.RuleCode).Should().Equal(null, "BR-22", "BR-18");
        (await CountAsync(c)).Should().Be(0);
    }

    [DockerFact]
    public async Task BR19_row_already_in_database_fails_whole_file()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        (await c.Service.ImportAsync(Batch(Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "150", c.StaffCode))))
            .IsSuccess.Should().BeTrue();

        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "102", "2026-10", "Electricity", "0", "10", c.StaffCode),
            Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "160", c.StaffCode)));

        result.Errors.Should().ContainSingle().Which.RuleCode.Should().Be("BR-19");
        (await CountAsync(c)).Should().Be(1);
    }

    [DockerFact]
    public async Task BR22_staff_code_of_user_without_staff_role_is_rejected()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var k = Guid.NewGuid().ToString("N")[..8];
        var code = $"AD{Interlocked.Increment(ref _staffNo)}";
        var user = new AppUser { UserName = $"r{k}@dorm.test", Email = $"r{k}@dorm.test", FullName = "Resident", StaffCode = code, IsActive = true };
        c.Db.Users.Add(user);
        await c.Db.SaveChangesAsync();
        var roleId = await c.Db.Roles.Where(r => r.Name == Roles.Resident).Select(r => r.Id).SingleAsync();
        c.Db.UserRoles.Add(new() { UserId = user.Id, RoleId = roleId });
        await c.Db.SaveChangesAsync();

        var result = await c.Service.ImportAsync(Batch(Reading(c.BuildingCode, "101", "2026-10", "Electricity", "0", "10", code)));

        result.Errors.Should().ContainSingle().Which.RuleCode.Should().Be("BR-22");
    }

    [DockerFact]
    public async Task BR23_month_with_active_invoice_is_locked()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var k = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var user = new AppUser { UserName = $"v{k}@dorm.test", Email = $"v{k}@dorm.test", FullName = "Resident" };
        var bed = new Bed { RoomId = c.Room101Id, BedCode = $"B{k}"[..6] };
        var resident = new Resident
        {
            User = user, StudentCode = $"S{k}", FullName = "Resident", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = $"s{k}@dorm.test", Status = ResidentStatus.Approved,
        };
        var month = new DateOnly(2026, 10, 1);
        var contract = new Contract { Resident = resident, Bed = bed, StartDate = month, EndDate = month.AddMonths(6), MonthlyRent = 1_200_000 };
        c.Db.AddRange(user, bed, resident, contract);
        await c.Db.SaveChangesAsync();
        c.Db.Invoices.Add(new Invoice
        {
            InvoiceNo = $"INV-{k}", ContractId = contract.Id, ResidentId = resident.Id, RoomId = c.Room101Id,
            Month = month, IssueDate = month.AddMonths(1), DueDate = month.AddMonths(1).AddDays(10), TotalAmount = 1_200_000,
        });
        await c.Db.SaveChangesAsync();

        var result = await c.Service.ImportAsync(Batch(Reading(c.BuildingCode, "101", "2026-10", "Water", "0", "10", c.StaffCode)));

        result.Errors.Should().ContainSingle().Which.RuleCode.Should().Be("BR-23");
    }

    [DockerFact]
    public async Task Failed_row_does_not_cascade_BR21_errors_to_later_months()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        var result = await c.Service.ImportAsync(Batch(
            Reading(c.BuildingCode, "101", "2026-10", "Electricity", "100", "90", c.StaffCode),
            Reading(c.BuildingCode, "101", "2026-11", "Electricity", "90", "120", c.StaffCode)));

        result.Errors.Should().ContainSingle().Which.RuleCode.Should().Be("BR-20");
    }

    [DockerFact]
    public async Task More_than_500_rows_is_a_schema_error()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        var rows = Enumerable.Range(1, 501)
            .Select(i => Reading(c.BuildingCode, $"R{i}", "2026-10", "Electricity", "0", "10", c.StaffCode)).ToArray();

        var result = await c.Service.ImportAsync(Batch(rows));

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e.Stage == "Schema");
    }
}

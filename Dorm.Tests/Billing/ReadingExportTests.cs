using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Application.Modules.Billing.Xml;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Billing;

/// <summary>UC11 - Xuat XML; file mau trong docs/xml-samples; XSD khop ma Housing (D-52, D-81).</summary>
public class ReadingExportTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 5, 0, 0, TimeSpan.Zero));
    private static readonly SemaphoreSlim SeedLock = new(1, 1);
    private static int _staffNo = 300;

    private static readonly Lazy<ReadingXmlSchema> Schema = new(() =>
    {
        using var xsd = typeof(Program).Assembly.GetManifestResourceStream("Dorm.Api.Schemas.UtilityReadings.xsd")!;
        return ReadingXmlSchema.Load(xsd);
    });

    private sealed record Ctx(AppDbContext Db, ReadingExportService Export, Building Building, int StaffId, int ElectricityId, int WaterId);

    private async Task<Ctx> NewCtxAsync(string? staffCode = "auto")
    {
        var db = pg.NewContext();
        await SeedLock.WaitAsync();
        try
        {
            await db.Database.MigrateAsync();
            if (!await db.Tariffs.AnyAsync(t => t.Code == "ELEC-X"))
            {
                db.Tariffs.AddRange(
                    new Tariff { Code = "ELEC-X", UtilityType = UtilityType.Electricity, UnitPrice = 3000, EffectiveFrom = new(2026, 1, 1) },
                    new Tariff { Code = "WATER-X", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = new(2026, 1, 1) });
                foreach (var name in Roles.All)
                    db.Roles.Add(new AppRole(name) { NormalizedName = name.ToUpperInvariant() });
                await db.SaveChangesAsync();
            }
        }
        finally { SeedLock.Release(); }

        var k = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var building = new Building { Code = $"K-{k}", Name = "Export" };   // co '-' (D-52)
        var staff = new AppUser
        {
            UserName = $"x{k}@dorm.test", Email = $"x{k}@dorm.test", FullName = "Staff", IsActive = true,
            StaffCode = staffCode == "auto" ? $"ST{Interlocked.Increment(ref _staffNo)}" : staffCode,
        };
        db.AddRange(building, staff);
        await db.SaveChangesAsync();
        var roleId = await db.Roles.Where(r => r.Name == Roles.MaintenanceStaff).Select(r => r.Id).SingleAsync();
        db.UserRoles.Add(new() { UserId = staff.Id, RoleId = roleId });
        await db.SaveChangesAsync();
        var e = await db.Tariffs.Where(t => t.Code == "ELEC-X").Select(t => t.Id).SingleAsync();
        var w = await db.Tariffs.Where(t => t.Code == "WATER-X").Select(t => t.Id).SingleAsync();
        return new Ctx(db, new ReadingExportService(db, Clock, Schema.Value), building, staff.Id, e, w);
    }

    private static async Task AddAsync(Ctx c, string roomNumber, UtilityType type, decimal prev, decimal cur)
    {
        var room = await c.Db.Rooms.FirstOrDefaultAsync(r => r.BuildingId == c.Building.Id && r.RoomNumber == roomNumber)
                   ?? new Room { BuildingId = c.Building.Id, RoomNumber = roomNumber, Floor = 1, Capacity = 4, MonthlyRentPerPerson = 1_000_000 };
        c.Db.UtilityReadings.Add(new UtilityReading
        {
            Room = room, Month = new(2026, 11, 1), UtilityType = type, PreviousReading = prev, CurrentReading = cur,
            TariffId = type == UtilityType.Electricity ? c.ElectricityId : c.WaterId, ReaderId = c.StaffId, ReadingDate = new(2026, 11, 30),
        });
        await c.Db.SaveChangesAsync();
    }

    private static ReadingExportQuery Query(Ctx c) => new() { Month = "2026-11", BuildingId = c.Building.Id };

    [DockerFact]
    public async Task Export_is_valid_xsd_and_round_trips_values()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await AddAsync(c, "A-101", UtilityType.Electricity, 1250, 1400);
        await AddAsync(c, "A-101", UtilityType.Water, 300, 318.25m);

        var result = await c.Export.ExportAsync(Query(c));

        result.IsSuccess.Should().BeTrue();
        result.Value!.Count.Should().Be(2);
        result.Value.FileName.Should().Be($"readings-2026-11-building-{c.Building.Id}.xml");
        var doc = XDocument.Parse(Encoding.UTF8.GetString(result.Value.Content));
        var errors = new List<string>();
        doc.Validate(Schema.Value.Set, (_, e) => errors.Add(e.Message));
        errors.Should().BeEmpty();

        XNamespace ns = ReadingXmlSchema.Namespace;
        var water = doc.Root!.Elements(ns + "Reading").Single(r => r.Element(ns + "UtilityType")!.Value == "Water");
        water.Element(ns + "BuildingCode")!.Value.Should().Be(c.Building.Code);
        water.Element(ns + "RoomNumber")!.Value.Should().Be("A-101");
        water.Element(ns + "CurrentReading")!.Value.Should().Be("318.25");
        water.Element(ns + "Tariff")!.Attribute("unitPrice")!.Value.Should().Be("15000");
        doc.Root.Attribute("exportedAt")!.Value.Should().Be("2026-12-10T05:00:00Z");
    }

    [DockerFact]
    public async Task D81_exported_file_imports_back_with_same_values()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;
        await AddAsync(c, "A-101", UtilityType.Electricity, 1250, 1400);
        await AddAsync(c, "A-101", UtilityType.Water, 300, 318.25m);
        await AddAsync(c, "B102", UtilityType.Electricity, 0, 75.5m);
        var before = await c.Db.UtilityReadings.AsNoTracking().Where(r => r.Room.BuildingId == c.Building.Id)
            .OrderBy(r => r.RoomId).ThenBy(r => r.UtilityType)
            .Select(r => new { r.RoomId, r.UtilityType, r.PreviousReading, r.CurrentReading, r.TariffId, r.ReaderId, r.ReadingDate })
            .ToListAsync();
        var file = (await c.Export.ExportAsync(Query(c))).Value!;

        // Xoa chi so cua toa roi nhap lai dung file vua xuat
        await c.Db.UtilityReadings.Where(r => r.Room.BuildingId == c.Building.Id).ExecuteDeleteAsync();
        c.Db.ChangeTracker.Clear();
        var import = new ReadingImportService(c.Db, new ReadingService(c.Db, Clock), Schema.Value);
        var result = await import.ImportAsync(new MemoryStream(file.Content));

        result.Errors.Should().BeEmpty();
        result.Imported.Should().Be(3);
        var after = await c.Db.UtilityReadings.AsNoTracking().Where(r => r.Room.BuildingId == c.Building.Id)
            .OrderBy(r => r.RoomId).ThenBy(r => r.UtilityType)
            .Select(r => new { r.RoomId, r.UtilityType, r.PreviousReading, r.CurrentReading, r.TariffId, r.ReaderId, r.ReadingDate })
            .ToListAsync();
        after.Should().Equal(before);
    }

    [DockerFact]
    public async Task No_readings_returns_404()
    {
        var c = await NewCtxAsync(); await using var _ = c.Db;

        (await c.Export.ExportAsync(Query(c))).StatusCode.Should().Be(404);
    }

    [DockerFact]
    public async Task Reader_without_staff_code_fails_xsd_and_returns_409()
    {
        var c = await NewCtxAsync(staffCode: null); await using var _ = c.Db;
        await AddAsync(c, "101", UtilityType.Electricity, 0, 10);

        var result = await c.Export.ExportAsync(Query(c));

        result.StatusCode.Should().Be(409);
        result.RuleCode.Should().Be("BR-22");
        result.Title.Should().Contain($"{c.Building.Code}-101").And.Contain("Electricity");
    }

    [Theory]
    [InlineData("valid.xml", true)]
    [InlineData("invalid-1.xml", false)]
    [InlineData("invalid-2.xml", false)]
    [InlineData("invalid-business.xml", true)]
    public void Sample_files_match_xsd(string file, bool valid)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Dorm.sln"))) dir = dir.Parent;
        var path = Path.Combine(dir!.FullName, "docs", "xml-samples", file);

        var errors = 0;
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, ValidationType = ValidationType.Schema, Schemas = Schema.Value.Set,
            ValidationFlags = XmlSchemaValidationFlags.ProcessIdentityConstraints | XmlSchemaValidationFlags.ReportValidationWarnings,
        };
        settings.ValidationEventHandler += (_, _) => errors++;
        using (var reader = XmlReader.Create(path, settings)) while (reader.Read()) { }

        (errors == 0).Should().Be(valid);
    }

    [Theory]
    [InlineData("A-101", true)]
    [InlineData("TOA-KTX-01", true)]
    [InlineData("a101", false)]
    [InlineData("-A1", false)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", false)]   // 21 ky tu
    public void D81_xsd_codes_follow_housing_format(string code, bool valid)
    {
        var xml = $"""
            <UtilityReadingBatch xmlns="urn:ssi05:utility-readings:v1"><Reading>
              <BuildingCode>{code}</BuildingCode><RoomNumber>{code}</RoomNumber><Month>2026-11</Month>
              <UtilityType>Water</UtilityType><PreviousReading>0</PreviousReading><CurrentReading>1</CurrentReading>
              <Tariff code="W" unitPrice="1"/><Reader staffCode="ST001"/><ReadingDate>2026-11-30</ReadingDate>
            </Reading></UtilityReadingBatch>
            """;
        var errors = new List<string>();
        XDocument.Parse(xml).Validate(Schema.Value.Set, (_, e) => errors.Add(e.Message));

        (errors.Count == 0).Should().Be(valid);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("2026-13", false)]
    [InlineData("2026-11", true)]
    public void Export_query_requires_month(string? month, bool valid)
    {
        new ReadingExportQueryValidator().Validate(new ReadingExportQuery { Month = month }).IsValid.Should().Be(valid);
    }
}

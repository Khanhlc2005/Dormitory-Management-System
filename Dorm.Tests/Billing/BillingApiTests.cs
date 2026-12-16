using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Tests.Billing;

/// <summary>
/// UC08, UC09, UC11 qua HTTP: tariffs, nhap chi so tay va export XML.
/// Kiem tra 401/403 theo role, ma loi 400/404/409 kem ruleCode va luong chinh (D-31, D-60, D-81).
/// </summary>
public class BillingApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly string DemoPassword = "Aa1!" + Guid.NewGuid().ToString("N");

    private WebApplicationFactory<Program> CreateFactory() =>
        TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = pg.ConnectionString,
            ["Jwt:Key"] = TestHost.RandomJwtKey(),
            ["Seed:Enabled"] = "true",
            ["Seed:BillingDemo"] = "true",
            ["Seed:DemoPassword"] = DemoPassword,
            ["Database:MigrateOnStartup"] = "true",
        });

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var login = (await res.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }

    private static async Task<string?> RuleCodeAsync(HttpResponseMessage res) =>
        (await res.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("ruleCode", out var code) ? code.GetString() : null;

    /// <summary>Phong rieng cho test, chua co chi so nao -> khong phu thuoc du lieu seed hay thu tu chay test.</summary>
    private static async Task<int> NewRoomAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var code = "T" + Random.Shared.Next(100, 999);
        var building = new Building { Code = code, Name = "Api Test Hall", Address = "Test", IsActive = true };
        db.Buildings.Add(building);
        await db.SaveChangesAsync();
        var room = new Room { BuildingId = building.Id, RoomNumber = code + "01", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000m, IsActive = true };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    [DockerFact]
    public async Task Billing_endpoints_return_401_without_token()
    {
        await using var factory = CreateFactory();
        var anon = factory.CreateClient();

        foreach (var url in new[] { "/api/tariffs", "/api/readings", "/api/readings/export?month=2026-10" })
            (await anon.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, url);
        (await anon.PostAsJsonAsync("/api/tariffs", new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anon.PostAsJsonAsync("/api/readings", new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Roles_are_enforced_on_tariffs_and_readings()
    {
        await using var factory = CreateFactory();
        var resident = await LoginAsync(factory, "resident@dorm.test");
        var staff = await LoginAsync(factory, "staff@dorm.test");
        var admin = await LoginAsync(factory, "admin@dorm.test");
        var finance = await LoginAsync(factory, "finance@dorm.test");
        var manager = await LoginAsync(factory, "manager@dorm.test");

        // Resident khong doc duoc du lieu Billing dung chung
        foreach (var url in new[] { "/api/tariffs", "/api/readings", "/api/readings/export?month=2026-10" })
            (await resident.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden, url);

        // Chi FinanceOfficer tao/sua tariff
        var tariff = new { code = "X-ROLE", utilityType = "Water", unitPrice = 15000, effectiveFrom = "2030-01-01" };
        (await staff.PostAsJsonAsync("/api/tariffs", tariff)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.PostAsJsonAsync("/api/tariffs", tariff)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await admin.PutAsJsonAsync("/api/tariffs/1", new { code = "X", unitPrice = 1 })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Chi DormitoryAdmin, MaintenanceStaff ghi chi so; Finance va Manager chi doc
        var reading = new { roomId = 1, month = "2026-06", utilityType = "Water", previousReading = 0, currentReading = 1, readingDate = "2026-06-30" };
        (await finance.PostAsJsonAsync("/api/readings", reading)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await manager.PostAsJsonAsync("/api/readings", reading)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await manager.GetAsync("/api/readings/export?month=2026-10")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        foreach (var client in new[] { admin, staff, finance, manager })
        {
            (await client.GetAsync("/api/tariffs")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await client.GetAsync("/api/readings")).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [DockerFact]
    public async Task Finance_creates_reads_and_updates_tariff()
    {
        await using var factory = CreateFactory();
        var finance = await LoginAsync(factory, "finance@dorm.test");
        var code = "API-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var from = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(5).ToString("yyyy-MM-dd");

        var created = await finance.PostAsJsonAsync("/api/tariffs", new { code, utilityType = "Water", unitPrice = 16000, effectiveFrom = from });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location.Should().NotBeNull();
        var tariff = (await created.Content.ReadFromJsonAsync<TariffDto>())!;
        tariff.Code.Should().Be(code);
        tariff.IsCurrent.Should().BeFalse("chua toi ngay hieu luc (D-98)");

        (await finance.GetFromJsonAsync<TariffDto>($"/api/tariffs/{tariff.Id}"))!.UnitPrice.Should().Be(16000);

        var updated = await finance.PutAsJsonAsync($"/api/tariffs/{tariff.Id}", new { code, unitPrice = 16500 });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.Content.ReadFromJsonAsync<TariffDto>())!.UnitPrice.Should().Be(16500);

        // Loc + phan trang
        var page = (await finance.GetFromJsonAsync<JsonElement>($"/api/tariffs?search={code}&pageSize=5"));
        page.GetProperty("items").GetArrayLength().Should().Be(1);
    }

    [DockerFact]
    public async Task Tariff_errors_return_400_404_409()
    {
        await using var factory = CreateFactory();
        var finance = await LoginAsync(factory, "finance@dorm.test");

        // 400: gia <= 0, loai sai, ngay qua khu (D-31)
        (await finance.PostAsJsonAsync("/api/tariffs", new { code = "BAD-0", utilityType = "Water", unitPrice = 0, effectiveFrom = "2030-01-01" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await finance.PostAsJsonAsync("/api/tariffs", new { code = "BAD-T", utilityType = "Gas", unitPrice = 1, effectiveFrom = "2030-01-01" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await finance.PostAsJsonAsync("/api/tariffs", new { code = "BAD-D", utilityType = "Water", unitPrice = 1, effectiveFrom = "2020-01-01" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await finance.GetAsync("/api/tariffs?utilityType=Gas")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 404
        (await finance.GetAsync("/api/tariffs/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await finance.PutAsJsonAsync("/api/tariffs/999999", new { code = "NONE", unitPrice = 1 })).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 409: trung ma voi tariff seed
        (await finance.PostAsJsonAsync("/api/tariffs", new { code = "ELEC-2026", utilityType = "Electricity", unitPrice = 1, effectiveFrom = "2040-01-01" }))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [DockerFact]
    public async Task Admin_records_and_updates_reading_with_rule_codes()
    {
        await using var factory = CreateFactory();
        var admin = await LoginAsync(factory, "admin@dorm.test");
        var roomId = await NewRoomAsync(factory);

        // BR-21: chi so dau tien cua phong phai co PreviousReading
        var noOpening = await admin.PostAsJsonAsync("/api/readings", new { roomId, month = "2026-06", utilityType = "Electricity", currentReading = 100, readingDate = "2026-06-30" });
        noOpening.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RuleCodeAsync(noOpening)).Should().Be("BR-21");

        var created = await admin.PostAsJsonAsync("/api/readings", new { roomId, month = "2026-06", utilityType = "Electricity", previousReading = 100, currentReading = 180, readingDate = "2026-06-30" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var reading = (await created.Content.ReadFromJsonAsync<ReadingDto>())!;
        reading.Consumption.Should().Be(80);
        reading.TariffCode.Should().Be("ELEC-2026");

        // BR-19: trung (phong, thang, loai)
        var duplicate = await admin.PostAsJsonAsync("/api/readings", new { roomId, month = "2026-06", utilityType = "Electricity", currentReading = 190, readingDate = "2026-06-30" });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await RuleCodeAsync(duplicate)).Should().Be("BR-19");

        // BR-20: thang sau nho hon chi so truoc
        var lower = await admin.PostAsJsonAsync("/api/readings", new { roomId, month = "2026-07", utilityType = "Electricity", currentReading = 150, readingDate = "2026-07-31" });
        lower.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RuleCodeAsync(lower)).Should().Be("BR-20");

        // Sua chi so moi
        var updated = await admin.PutAsJsonAsync($"/api/readings/{reading.Id}", new { currentReading = 200, readingDate = "2026-06-30" });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await updated.Content.ReadFromJsonAsync<ReadingDto>())!.Consumption.Should().Be(100);

        (await admin.GetFromJsonAsync<ReadingDto>($"/api/readings/{reading.Id}"))!.CurrentReading.Should().Be(200);
        var list = await admin.GetFromJsonAsync<JsonElement>($"/api/readings?roomId={roomId}");
        list.GetProperty("items").GetArrayLength().Should().Be(1);
    }

    [DockerFact]
    public async Task Reading_errors_return_400_and_404()
    {
        await using var factory = CreateFactory();
        var staff = await LoginAsync(factory, "staff@dorm.test");

        (await staff.PostAsJsonAsync("/api/readings", new { roomId = 999999, month = "2026-06", utilityType = "Water", previousReading = 0, currentReading = 1, readingDate = "2026-06-30" }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await staff.PostAsJsonAsync("/api/readings", new { roomId = 1, month = "2026-13", utilityType = "Water", previousReading = 0, currentReading = 1, readingDate = "2026-06-30" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await staff.PostAsJsonAsync("/api/readings", new { roomId = 1, month = "2026-06", utilityType = "Water", previousReading = 10, currentReading = 5, readingDate = "2026-06-30" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await staff.GetAsync("/api/readings/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await staff.PutAsJsonAsync("/api/readings/999999", new { currentReading = 1, readingDate = "2026-06-30" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await staff.GetAsync("/api/readings?month=2026-13")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerFact]
    public async Task Finance_exports_readings_as_xml()
    {
        await using var factory = CreateFactory();
        var finance = await LoginAsync(factory, "finance@dorm.test");

        var res = await finance.GetAsync("/api/readings/export?month=2026-10");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        res.Content.Headers.ContentType!.MediaType.Should().Be("application/xml");
        res.Content.Headers.ContentDisposition!.FileName.Should().Contain("2026-10");
        var doc = XDocument.Parse(await res.Content.ReadAsStringAsync());
        doc.Root!.Name.NamespaceName.Should().Be("urn:ssi05:utility-readings:v1");
        doc.Root.Elements().Should().NotBeEmpty();

        // D-81: thang khong co du lieu -> 404; month sai -> 400
        (await finance.GetAsync("/api/readings/export?month=2025-01")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await finance.GetAsync("/api/readings/export?month=2026-13")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await finance.GetAsync("/api/readings/export")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}

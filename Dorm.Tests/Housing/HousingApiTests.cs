using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Housing;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Housing;

/// <summary>Qua HTTP that: phan quyen 401/403, 201 + Location, ProblemDetails 409 co ruleCode, HousingSeed v1.</summary>
public class HousingApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly string DemoPassword = "Aa1!" + Guid.NewGuid().ToString("N");

    private WebApplicationFactory<Program> CreateFactory() =>
        TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = pg.ConnectionString,
            ["Jwt:Key"] = TestHost.RandomJwtKey(),
            ["Seed:Enabled"] = "true",
            ["Seed:DemoPassword"] = DemoPassword,
            ["Database:MigrateOnStartup"] = "true",
        });

    private static async Task<HttpClient> ClientAsAsync(WebApplicationFactory<Program> factory, string? email)
    {
        var client = factory.CreateClient();
        if (email is null) return client;
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token);
        return client;
    }

    private static string NewCode() => "H" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    [DockerFact]
    public async Task Unauthenticated_returns_401_and_non_admin_writes_return_403()
    {
        await using var factory = CreateFactory();
        var body = new CreateBuildingRequest(NewCode(), "Toa", null);

        (await (await ClientAsAsync(factory, null)).GetAsync("/api/buildings")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var resident = await ClientAsAsync(factory, "resident@dorm.test");
        (await resident.PostAsJsonAsync("/api/buildings", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await resident.GetAsync("/api/buildings")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var staff = await ClientAsAsync(factory, "staff@dorm.test");
        (await staff.PostAsJsonAsync("/api/buildings", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await staff.GetAsync("/api/buildings")).StatusCode.Should().Be(HttpStatusCode.OK);

        var finance = await ClientAsAsync(factory, "finance@dorm.test");
        (await finance.DeleteAsync("/api/beds/1")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [DockerFact]
    public async Task Admin_create_returns_201_with_location_and_list_is_paged()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var code = NewCode();

        var created = await admin.PostAsJsonAsync("/api/buildings", new CreateBuildingRequest(code, "Toa moi", "Dia chi gia"));
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location!.ToString().Should().EndWith($"/api/buildings/{(await created.Content.ReadFromJsonAsync<BuildingDto>())!.Id}");

        var page = await admin.GetFromJsonAsync<PagedResult<BuildingDto>>($"/api/buildings?search={code}&sort=code&order=asc&page=1&pageSize=10");
        page!.TotalCount.Should().Be(1);
        page.Items.Single().Code.Should().Be(code);
        (page.Page, page.PageSize).Should().Be((1, 10));

        var badSort = await admin.GetAsync("/api/buildings?sort=password");
        badSort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await badSort.Content.ReadAsStringAsync()).Should().Contain("\"errors\"");

        (await admin.GetAsync("/api/buildings/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task BR01_AddBed_WhenAtCapacity_Returns409_ProblemDetails_WithRuleCode()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");

        var building = await (await admin.PostAsJsonAsync("/api/buildings", new CreateBuildingRequest(NewCode(), "Toa", null)))
            .Content.ReadFromJsonAsync<BuildingDto>();
        var roomRes = await admin.PostAsJsonAsync("/api/rooms", new CreateRoomRequest(building!.Id, "X101", 1, 1, 1_000_000));
        roomRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var room = await roomRes.Content.ReadFromJsonAsync<RoomDto>();

        var bed = await admin.PostAsJsonAsync($"/api/rooms/{room!.Id}/beds", new CreateBedRequest("X101-1"));
        bed.StatusCode.Should().Be(HttpStatusCode.Created);
        bed.Headers.Location.Should().NotBeNull();

        var overflow = await admin.PostAsJsonAsync($"/api/rooms/{room.Id}/beds", new CreateBedRequest("X101-2"));
        overflow.StatusCode.Should().Be(HttpStatusCode.Conflict);
        overflow.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        using var problem = JsonDocument.Parse(await overflow.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("ruleCode").GetString().Should().Be("BR-01");
        problem.RootElement.GetProperty("status").GetInt32().Should().Be(409);
        problem.RootElement.GetProperty("detail").GetString().Should().StartWith("BR-01");

        var badRoom = await admin.PostAsJsonAsync("/api/rooms", new CreateRoomRequest(building.Id, "X102", 1, 0, 1_000_000));
        badRoom.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerFact]
    public async Task HousingSeed_v1_creates_3_buildings_18_rooms_72_beds_and_is_idempotent()
    {
        // Khoi dong 2 lan: lan 2 khong them gi (idempotent).
        await using (var first = CreateFactory()) await first.CreateClient().GetAsync("/health");
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");

        await using var db = pg.NewContext();
        var codes = HousingSeed.Buildings.Select(b => b.Code).ToArray();
        var seededRooms = db.Rooms.Where(r => codes.Contains(r.Building.Code));
        (await db.Buildings.CountAsync(b => codes.Contains(b.Code))).Should().Be(3);
        (await seededRooms.CountAsync()).Should().Be(18);
        (await db.Beds.CountAsync(b => codes.Contains(b.Room.Building.Code))).Should().Be(72);
        (await db.Beds.CountAsync(b => codes.Contains(b.Room.Building.Code) && b.Status == BedStatus.Maintenance)).Should().Be(3);
        (await seededRooms.Where(r => !r.IsActive).Select(r => r.RoomNumber).ToListAsync()).Should().Equal("C203");

        var a101 = await seededRooms.SingleAsync(r => r.RoomNumber == "A101");
        a101.MonthlyRentPerBed.Should().Be(1_200_000m);
        a101.Capacity.Should().Be(4);

        // Qua API: phong A101 co 4 giuong, chua ai o (chua co hop dong mau o v1).
        var detail = await admin.GetFromJsonAsync<RoomDetailDto>($"/api/rooms/{a101.Id}");
        detail!.Beds.Should().HaveCount(4).And.OnlyContain(b => !b.IsOccupied);
    }
}

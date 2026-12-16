using System.Net;
using System.Net.Http.Json;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dorm.Tests.Housing;

/// <summary>D-100: them cong don, doi trang thai tach/gop, gioi han 999, phan quyen nhu Rooms.</summary>
public class FurnitureApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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

    private static async Task<int> NewRoomAsync(HttpClient admin)
    {
        var code = "F" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var building = await (await admin.PostAsJsonAsync("/api/buildings", new CreateBuildingRequest(code, "Toa", null)))
            .Content.ReadFromJsonAsync<BuildingDto>();
        var room = await (await admin.PostAsJsonAsync("/api/rooms", new CreateRoomRequest(building!.Id, "F101", 1, 4, 1_000_000)))
            .Content.ReadFromJsonAsync<RoomDto>();
        return room!.Id;
    }

    private static async Task<FurnitureDto> AddAsync(HttpClient admin, int roomId, string name, int qty, string? status = null)
    {
        var res = await admin.PostAsJsonAsync($"/api/rooms/{roomId}/furniture", new AddFurnitureRequest(name, qty, status));
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await res.Content.ReadFromJsonAsync<FurnitureDto>())!;
    }

    private static Task<List<FurnitureDto>?> ListAsync(HttpClient c, int roomId) =>
        c.GetFromJsonAsync<List<FurnitureDto>>($"/api/rooms/{roomId}/furniture");

    [DockerFact]
    public async Task Permissions_follow_rooms()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var roomId = await NewRoomAsync(admin);
        var item = await AddAsync(admin, roomId, "Mattress", 2);

        (await (await ClientAsAsync(factory, null)).GetAsync($"/api/rooms/{roomId}/furniture")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var resident = await ClientAsAsync(factory, "resident@dorm.test");
        (await resident.GetAsync($"/api/rooms/{roomId}/furniture")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        foreach (var email in new[] { "staff@dorm.test", "finance@dorm.test" })
        {
            var client = await ClientAsAsync(factory, email);
            (await client.GetAsync($"/api/rooms/{roomId}/furniture")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await client.PostAsJsonAsync($"/api/rooms/{roomId}/furniture", new AddFurnitureRequest("Desk", 1, null)))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await client.PostAsJsonAsync($"/api/furniture/{item.Id}/status", new ChangeFurnitureStatusRequest("Broken", 1)))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await client.DeleteAsync($"/api/furniture/{item.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [DockerFact]
    public async Task Add_same_name_and_status_accumulates_ignoring_case()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var roomId = await NewRoomAsync(admin);

        var first = await AddAsync(admin, roomId, "Desk", 2);
        var again = await AddAsync(admin, roomId, "  dESK ", 3);
        again.Id.Should().Be(first.Id);
        again.Quantity.Should().Be(5);
        again.Name.Should().Be("Desk");

        var broken = await AddAsync(admin, roomId, "Desk", 1, "Broken");
        broken.Id.Should().NotBe(first.Id);
        (await ListAsync(admin, roomId)).Should().HaveCount(2);
    }

    [DockerFact]
    public async Task Change_status_splits_then_merges_and_a_full_move_changes_in_place()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var roomId = await NewRoomAsync(admin);
        var desk = await AddAsync(admin, roomId, "Desk", 5);

        // Chuyen mot phan: tach thanh dong Broken moi.
        var split = await (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Broken", 2)))
            .Content.ReadFromJsonAsync<FurnitureDto>();
        split!.Should().Match<FurnitureDto>(f => f.Quantity == 2 && f.Status == "Broken" && f.Id != desk.Id);
        (await ListAsync(admin, roomId))!.Single(f => f.Status == "Available").Quantity.Should().Be(3);

        // Chuyen them mot phan vao dong Broken da co: cong don.
        await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Broken", 1));
        var rows = (await ListAsync(admin, roomId))!;
        rows.Single(f => f.Status == "Broken").Quantity.Should().Be(3);
        rows.Single(f => f.Status == "Available").Quantity.Should().Be(2);

        // Chuyen het dong Available vao dong Broken: gop, dong nguon bien mat.
        var merged = await (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Broken", 2)))
            .Content.ReadFromJsonAsync<FurnitureDto>();
        merged!.Quantity.Should().Be(5);
        (await ListAsync(admin, roomId)).Should().ContainSingle().Which.Id.Should().Be(split.Id);

        // Chuyen het mot dong khong co dong dich: doi trang thai tai cho.
        var chair = await AddAsync(admin, roomId, "Chair", 4);
        var moved = await (await admin.PostAsJsonAsync($"/api/furniture/{chair.Id}/status", new ChangeFurnitureStatusRequest("Broken", 4)))
            .Content.ReadFromJsonAsync<FurnitureDto>();
        moved!.Should().Match<FurnitureDto>(f => f.Id == chair.Id && f.Status == "Broken" && f.Quantity == 4);
    }

    [DockerFact]
    public async Task Invalid_input_returns_400_and_rule_violations_return_409()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var roomId = await NewRoomAsync(admin);
        var desk = await AddAsync(admin, roomId, "Desk", 5);

        foreach (var bad in new[]
                 {
                     new AddFurnitureRequest("", 1, null), new AddFurnitureRequest("   ", 1, null),
                     new AddFurnitureRequest(new string('x', 101), 1, null), new AddFurnitureRequest("Lamp", 0, null),
                     new AddFurnitureRequest("Lamp", 1000, null), new AddFurnitureRequest("Lamp", 1, "Lost"),
                 })
            (await admin.PostAsJsonAsync($"/api/rooms/{roomId}/furniture", bad)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Lost", 1)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Broken", 0)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Nghiep vu: vuot so luong hien co, trung trang thai, gop vuot 999 -> 409.
        (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Broken", 6)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Available", 1)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        await AddAsync(admin, roomId, "Desk", 998, "Broken");
        (await admin.PostAsJsonAsync($"/api/rooms/{roomId}/furniture", new AddFurnitureRequest("Desk", 2, "Broken")))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await admin.PostAsJsonAsync($"/api/furniture/{desk.Id}/status", new ChangeFurnitureStatusRequest("Broken", 2)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ListAsync(admin, roomId))!.Single(f => f.Status == "Available").Quantity.Should().Be(5); // khong doi sau 409

        (await admin.GetAsync("/api/rooms/999999/furniture")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.PostAsJsonAsync("/api/rooms/999999/furniture", new AddFurnitureRequest("Desk", 1, null)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.PostAsJsonAsync("/api/furniture/999999/status", new ChangeFurnitureStatusRequest("Broken", 1)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.DeleteAsync("/api/furniture/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [DockerFact]
    public async Task Delete_removes_the_row()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var roomId = await NewRoomAsync(admin);
        var desk = await AddAsync(admin, roomId, "Desk", 2);

        (await admin.DeleteAsync($"/api/furniture/{desk.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListAsync(admin, roomId)).Should().BeEmpty();
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Tests.Service;

public class DashboardApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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

    private static async Task<HttpClient> LoginAsAsync(WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var login = (await res.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }

    /// <summary>Dam bao co 1 hop dong dang hieu luc roi chay ServiceSeed (tao cac don sua chua mau dang mo).</summary>
    private static async Task SeedOpenRepairsAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var clock = sp.GetRequiredService<TimeProvider>();
        var today = Dorm.Application.Common.VietnamTime.Today(clock);

        var bed = await db.Beds
            .Include(b => b.Room)
            .FirstOrDefaultAsync(b => b.Status == BedStatus.Available && b.Room.IsActive);

        if (bed is null)
        {
            var activeBld = new Building { Code = "D1", Name = "Dash Hall", Address = "Test", IsActive = true };
            db.Buildings.Add(activeBld);
            await db.SaveChangesAsync();

            var room = new Room { BuildingId = activeBld.Id, RoomNumber = "D101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000m, IsActive = true };
            db.Rooms.Add(room);
            await db.SaveChangesAsync();

            bed = new Bed { RoomId = room.Id, BedCode = "D101-1", Status = BedStatus.Available, Room = room };
            db.Beds.Add(bed);
            await db.SaveChangesAsync();
        }

        var residentUser = await db.Users.FirstAsync(u => u.Email == "resident@dorm.test");
        var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == residentUser.Id);
        if (resident is null)
        {
            resident = new Resident
            {
                UserId = residentUser.Id,
                StudentCode = "SVD001",
                FullName = residentUser.FullName,
                DateOfBirth = new DateOnly(2005, 1, 1),
                Phone = "0901234567",
                Email = residentUser.Email!,
                Status = ResidentStatus.Approved,
            };
            db.Residents.Add(resident);
            await db.SaveChangesAsync();
        }

        if (!await db.Contracts.AnyAsync(c =>
                c.ResidentId == resident.Id
                && c.Status == ContractStatus.Active
                && c.StartDate <= today
                && c.EndDate >= today))
        {
            db.Contracts.Add(new Contract
            {
                ResidentId = resident.Id,
                BedId = bed.Id,
                StartDate = today.AddMonths(-1),
                EndDate = today.AddMonths(3),
                MonthlyRent = bed.Room.MonthlyRentPerBed,
                Status = ContractStatus.Active,
            });
            await db.SaveChangesAsync();
        }

        await ServiceSeed.SeedAsync(sp);
    }

    [DockerFact]
    public async Task Dashboard_endpoints_enforce_401_and_403_by_role()
    {
        await using var factory = CreateFactory();
        var anon = factory.CreateClient();
        var resident = await LoginAsAsync(factory, "resident@dorm.test");

        var endpoints = new[]
        {
            "/api/dashboard/summary",
            "/api/dashboard/by-building",
            "/api/dashboard/monthly",
            "/api/dashboard/abnormal-usage",
        };

        foreach (var url in endpoints)
        {
            (await anon.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await resident.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // Cac role noi bo (Admin, Manager, Finance, Staff) duoc phep truy cap Dashboard (muc 4 & 9).
        foreach (var email in new[] { "admin@dorm.test", "manager@dorm.test", "finance@dorm.test", "staff@dorm.test" })
        {
            var client = await LoginAsAsync(factory, email);
            (await client.GetAsync("/api/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [DockerFact]
    public async Task Dashboard_returns_valid_schema_and_handles_empty_building_and_missing_billing()
    {
        await using var factory = CreateFactory();
        var manager = await LoginAsAsync(factory, "manager@dorm.test");

        // Tu tao 1 toa nha co phong/giuong/resident + 1 toa nha trong de kiem tra OccupancyRate = null
        int emptyBuildingId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await SeedOpenRepairsAsync(scope.ServiceProvider);

            var emptyBld = new Building
            {
                Code = "E" + Random.Shared.Next(10, 99),
                Name = "Empty Hall",
                Address = "Test",
                IsActive = true
            };
            db.Buildings.Add(emptyBld);
            await db.SaveChangesAsync();
            emptyBuildingId = emptyBld.Id;
        }

        // 1. Summary
        var summaryRes = await manager.GetAsync("/api/dashboard/summary");
        summaryRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var summary = (await summaryRes.Content.ReadFromJsonAsync<DashboardSummaryDto>())!;
        summary.Beds.TotalBeds.Should().BeGreaterThanOrEqualTo(1);
        summary.Repairs.OpenRepairs.Should().BeGreaterThanOrEqualTo(3);
        summary.Revenue.Should().Be(0m);
        summary.OverdueInvoiceCount.Should().Be(0);

        // Summary cho toa nha trong -> OccupancyRate = null
        var emptySummary = await manager.GetFromJsonAsync<DashboardSummaryDto>($"/api/dashboard/summary?buildingId={emptyBuildingId}");
        emptySummary.Should().NotBeNull();
        emptySummary!.Beds.UsableBeds.Should().Be(0);
        emptySummary.OccupancyRate.Should().BeNull();

        // 2. By building
        var byBuilding = await manager.GetFromJsonAsync<DashboardByBuildingDto>("/api/dashboard/by-building");
        byBuilding.Should().NotBeNull();
        byBuilding!.Items.Should().Contain(b => b.BuildingId == emptyBuildingId && b.OccupancyRate == null);
        byBuilding.Total.BuildingCode.Should().Be("TOTAL");
        byBuilding.Total.OpenRepairs.Should().Be(byBuilding.Items.Sum(x => x.OpenRepairs));

        // 3. Monthly (3 thang cu the)
        var monthly = await manager.GetFromJsonAsync<List<MonthlyReportPointDto>>("/api/dashboard/monthly?from=2026-10&to=2026-12");
        monthly.Should().NotBeNull();
        monthly!.Select(x => x.Month).Should().Equal("2026-10", "2026-11", "2026-12");

        // 4. Abnormal usage (tra rong an toan khi chua co Billing)
        var abnormal = await manager.GetFromJsonAsync<List<AbnormalUsageDto>>("/api/dashboard/abnormal-usage");
        abnormal.Should().NotBeNull();
        abnormal!.Should().BeEmpty();

        // 5. Validation 400 cho tham so sai
        (await manager.GetAsync("/api/dashboard/summary?from=2026-12&to=2026-10")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await manager.GetAsync("/api/dashboard/summary?from=invalid")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await manager.GetAsync("/api/dashboard/abnormal-usage?utilityType=Gas")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Issue #41: don dang mo dem tai thoi diem hien tai, khong phu thuoc ky loc; don da xong van theo ky.</summary>
    [DockerFact]
    public async Task Open_repairs_are_counted_now_regardless_of_period()
    {
        await using var factory = CreateFactory();
        var manager = await LoginAsAsync(factory, "manager@dorm.test");
        using (var scope = factory.Services.CreateScope())
            await SeedOpenRepairsAsync(scope.ServiceProvider);

        // Ky 1 nam truoc: khong co don nao tao trong ky nay (seed tao don o thoi diem hien tai)
        var past = DateTime.UtcNow.AddYears(-1).ToString("yyyy-MM");
        var summary = (await manager.GetFromJsonAsync<DashboardSummaryDto>($"/api/dashboard/summary?from={past}&to={past}"))!;
        summary.Repairs.OpenRepairs.Should().BeGreaterThanOrEqualTo(3);
        summary.Repairs.OpenRepairs.Should().Be(summary.Repairs.Submitted + summary.Repairs.Assigned + summary.Repairs.InProgress);
        summary.Repairs.Completed.Should().Be(0);

        var byBuilding = (await manager.GetFromJsonAsync<DashboardByBuildingDto>($"/api/dashboard/by-building?from={past}&to={past}"))!;
        byBuilding.Total.OpenRepairs.Should().BeGreaterThanOrEqualTo(3);
        byBuilding.Total.CompletedRepairs.Should().Be(0);

        // Ky chua hom nay: don da dong tao trong ky van duoc dem (review PR #45 nit a)
        var now = DateTime.UtcNow.AddHours(7).ToString("yyyy-MM");
        var current = (await manager.GetFromJsonAsync<DashboardSummaryDto>($"/api/dashboard/summary?from={now}&to={now}"))!;
        current.Repairs.Completed.Should().BeGreaterThanOrEqualTo(1);
        current.Repairs.OpenRepairs.Should().Be(summary.Repairs.OpenRepairs);
    }
}

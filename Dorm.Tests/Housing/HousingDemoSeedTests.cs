using System.Net;
using System.Net.Http.Json;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Housing;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Housing;

/// <summary>Test tu kiem du lieu demo Housing (D-94): BR-09, BR-11, BR-12, BR-13 va cac ca cho bao cao.</summary>
public class HousingDemoSeedTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly string DemoPassword = "Aa1!" + Guid.NewGuid().ToString("N");
    private static readonly DateOnly Anchor = new(2026, 12, 7);

    private WebApplicationFactory<Program> CreateFactory(bool billing = false) =>
        TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = pg.ConnectionString,
            ["Jwt:Key"] = TestHost.RandomJwtKey(),
            ["Seed:Enabled"] = "true",
            ["Seed:HousingDemo"] = "true",
            ["Seed:BillingDemo"] = billing ? "true" : "false",
            ["Seed:DemoPassword"] = DemoPassword,
            ["Database:MigrateOnStartup"] = "true",
        });

    [DockerFact]
    public async Task Seed_data_respects_BR09_BR11_BR12_BR13_and_covers_all_cases()
    {
        await using (var first = CreateFactory()) first.CreateClient();
        await using var factory = CreateFactory(); // chay seed lan hai: khong tao them
        var client = factory.CreateClient();

        await using var db = pg.NewContext();
        var residents = await db.Residents.AsNoTracking().ToListAsync();
        var contracts = await db.Contracts.AsNoTracking()
            .Include(c => c.Resident).Include(c => c.Room).ThenInclude(r => r.Building)
            .ToListAsync();

        residents.Should().HaveCount(55);
        residents.GroupBy(r => r.Status).ToDictionary(g => g.Key, g => g.Count()).Should().BeEquivalentTo(
            new Dictionary<ResidentStatus, int>
            {
                [ResidentStatus.Approved] = 44, [ResidentStatus.Pending] = 5,
                [ResidentStatus.Rejected] = 3, [ResidentStatus.Inactive] = 3,
            });
        residents.Where(r => r.Status == ResidentStatus.Rejected).Should().OnlyContain(r => r.ReviewNote != null);
        contracts.Should().HaveCount(HousingSeed.DemoResidents.Sum(r => r.Stays.Length), "khong stay nao bi bo qua");

        var overlaps = from a in contracts
                       from b in contracts
                       where a.Id < b.Id && a.ResidentId == b.ResidentId
                           && a.StartDate <= b.EndDate && b.StartDate <= a.EndDate
                       select (a.Id, b.Id);
        overlaps.Should().BeEmpty("BR-12");
        foreach (var room in contracts.GroupBy(c => c.Room))
            ContractOverlap.MaxConcurrent(room.Select(c => (c.StartDate, c.EndDate)), DateOnly.MinValue, DateOnly.MaxValue)
                .Should().BeLessThanOrEqualTo(room.Key.Capacity, $"BR-11, room {room.Key.RoomNumber}");
        contracts.Should().OnlyContain(c => c.EndDate >= c.StartDate && c.EndDate <= c.StartDate.AddMonths(12), "BR-13");
        contracts.Should().OnlyContain(c => c.MonthlyRent == c.Room.MonthlyRentPerPerson, "BR-13");
        contracts.Where(c => c.Resident.Status != ResidentStatus.Approved)
            .Should().OnlyContain(c => c.Resident.Status == ResidentStatus.Inactive && c.EndDate < Anchor, "BR-09");
        contracts.Where(c => c.EndDate >= Anchor).Should().OnlyContain(c =>
            c.Room.IsActive && c.Room.Building.IsActive, "BR-05");

        contracts.Should().Contain(c => c.Status == ContractStatus.Terminated);
        contracts.Should().Contain(c => c.Status == ContractStatus.Active && c.EndDate < Anchor);
        contracts.Should().Contain(c => c.StartDate.Day != 1);
        contracts.Should().Contain(c => c.StartDate > Anchor);
        contracts.Should().NotContain(c => c.Room.RoomNumber == "C202");

        // A101 thang 11/2026: dung X (ca thang) va Y (tu 16/11)
        var a101 = contracts.Where(c => c.Room.RoomNumber == "A101").OrderBy(c => c.StartDate).ToList();
        a101.Select(c => (c.Resident.Email, c.StartDate, c.MonthlyRent)).Should().Equal(
            (HousingSeed.DemoResidentEmail, new DateOnly(2026, 6, 1), 1_200_000m),
            ("billing.y@dorm.test", new DateOnly(2026, 11, 16), 1_200_000m));

        // 4 tai khoan demo dang o; r5 co them hop dong cu da Terminated
        string[] demo = [HousingSeed.DemoResidentEmail, "billing.r3@dorm.test", "billing.r4@dorm.test", "billing.r5@dorm.test"];
        foreach (var email in demo)
        {
            contracts.Should().Contain(c => c.Resident.Email == email && c.Status == ContractStatus.Active
                && c.StartDate <= Anchor && c.EndDate >= Anchor);
            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
            login.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        contracts.Should().Contain(c => c.Resident.Email == "billing.r5@dorm.test" && c.Status == ContractStatus.Terminated);
    }

    [DockerFact]
    public async Task BillingSeed_reuses_housing_contracts_and_generates_invoices()
    {
        await using var factory = CreateFactory(billing: true);
        factory.CreateClient();

        await using var db = pg.NewContext();
        (await db.Residents.CountAsync()).Should().Be(55);
        (await db.Contracts.CountAsync()).Should().Be(HousingSeed.DemoResidents.Sum(r => r.Stays.Length));
        var invoiced = await db.Invoices.Select(i => i.Resident.Email).Distinct().ToListAsync();
        invoiced.Should().Contain([HousingSeed.DemoResidentEmail, "billing.r3@dorm.test",
            "billing.r4@dorm.test", "billing.r5@dorm.test"]);
    }
}

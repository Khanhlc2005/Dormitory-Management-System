using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dorm.Application.Common;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dorm.Tests.Billing;

/// <summary>UC13, UC14 qua HTTP: huy hoa don, ghi thanh toan, xem thanh toan chi FinanceOfficer.</summary>
public class InvoicePaymentApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var login = (await res.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }

    [DockerTheory]
    [InlineData("resident@dorm.test")]
    [InlineData("manager@dorm.test")]
    [InlineData("admin@dorm.test")]
    public async Task Only_finance_can_cancel_pay_and_list_payments(string email)
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, email);

        (await client.PostAsJsonAsync("/api/invoices/1/cancel", new { reason = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync("/api/invoices/1/payments", new { amount = 1000, method = "Cash" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/payments")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [DockerFact]
    public async Task Finance_gets_400_for_invalid_payment_and_404_for_missing_invoice()
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "finance@dorm.test");

        (await client.PostAsJsonAsync("/api/invoices/1/payments", new { amount = 1000, method = "BankTransfer" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.PostAsJsonAsync($"/api/invoices/{int.MaxValue}/payments", new { amount = 1000, method = "Cash" }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.GetAsync("/api/payments?from=2026-12-05&to=2026-12-01")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>Tao 1 hoa don 1.000.000 d lap hom qua (gio VN) qua DbContext cua app.</summary>
    private static async Task<int> InvoiceAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = VietnamTime.Today(TimeProvider.System);
        var k = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var building = new Building { Code = $"P{k}", Name = "Api" };
        var room = new Room { Building = building, RoomNumber = "101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_000_000 };
        var user = new AppUser { UserName = $"p{k}@dorm.test", Email = $"p{k}@dorm.test", FullName = "Resident" };
        var resident = new Resident
        {
            User = user, StudentCode = $"P{k}", FullName = "Resident", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = $"pr{k}@dorm.test", Status = ResidentStatus.Approved,
        };
        var bed = new Bed { Room = room, BedCode = $"B{k}"[..6] };
        var contract = new Contract { Resident = resident, Bed = bed, StartDate = today.AddMonths(-3), EndDate = today.AddMonths(6), MonthlyRent = 1_000_000 };
        var invoice = new Invoice
        {
            InvoiceNo = $"INV-API-{k}", Contract = contract, Resident = resident, Room = room,
            Month = new DateOnly(today.Year, today.Month, 1).AddMonths(-1), IssueDate = today.AddDays(-1), DueDate = today.AddDays(9),
            TotalAmount = 1_000_000,
        };
        db.AddRange(building, room, user, resident, bed, contract, invoice);
        await db.SaveChangesAsync();
        return invoice.Id;
    }

    [DockerFact]
    public async Task Finance_records_payments_cancels_and_lists_over_http()
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "finance@dorm.test");
        var invoiceId = await InvoiceAsync(factory);
        var paidUtc = DateTime.UtcNow.AddMinutes(-5);

        // Cung mot thoi diem: dang "Z" va dang "+07:00" phai cho cung PaidAt (D-76)
        var zulu = paidUtc.ToString("yyyy-MM-ddTHH:mm:ss'Z'");
        var plus7 = paidUtc.AddHours(7).ToString("yyyy-MM-ddTHH:mm:ss") + "+07:00";
        var first = await client.PostAsJsonAsync($"/api/invoices/{invoiceId}/payments", new { amount = 300_000, method = "Cash", paidAt = zulu });
        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        var second = await client.PostAsJsonAsync($"/api/invoices/{invoiceId}/payments",
            new { amount = 100_000, method = "BankTransfer", referenceNo = "VCB-1", paidAt = plus7 });
        second.StatusCode.Should().Be(HttpStatusCode.OK, await second.Content.ReadAsStringAsync());

        var detail = await second.Content.ReadFromJsonAsync<JsonElement>();
        detail.GetProperty("invoice").GetProperty("status").GetString().Should().Be("PartiallyPaid");
        detail.GetProperty("invoice").GetProperty("balance").GetDecimal().Should().Be(600_000);
        var payments = detail.GetProperty("payments").EnumerateArray().ToList();
        payments.Should().HaveCount(2);
        payments[0].GetProperty("recordedByName").GetString().Should().Be("Demo Finance");
        payments[0].GetProperty("paidAt").GetDateTime().Should().Be(payments[1].GetProperty("paidAt").GetDateTime());

        var list = await client.GetFromJsonAsync<JsonElement>("/api/payments?pageSize=100");
        list.GetProperty("items").EnumerateArray().Count(p => p.GetProperty("invoiceId").GetInt32() == invoiceId).Should().Be(2);

        var other = await InvoiceAsync(factory);
        var cancel = await client.PostAsJsonAsync($"/api/invoices/{other}/cancel", new { reason = "Lap nham" });
        cancel.StatusCode.Should().Be(HttpStatusCode.OK);
        (await cancel.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invoice").GetProperty("status").GetString().Should().Be("Cancelled");
    }
}

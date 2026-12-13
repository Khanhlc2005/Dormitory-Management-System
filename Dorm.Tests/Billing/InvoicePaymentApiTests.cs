using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dorm.Application.Modules.Access.Dtos;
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
}

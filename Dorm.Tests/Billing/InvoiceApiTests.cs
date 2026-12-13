using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Dorm.Tests.Billing;

/// <summary>UC12 qua HTTP: chi FinanceOfficer, month sai -> 400, thang chua ket thuc -> 400 kem ruleCode BR-25.</summary>
public class InvoiceApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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
    [InlineData("staff@dorm.test")]
    [InlineData("admin@dorm.test")]
    [InlineData("resident@dorm.test")]
    public async Task Only_finance_can_generate(string email)
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, email);

        var res = await client.PostAsJsonAsync("/api/invoices/generate", new { month = "2026-01" });

        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [DockerTheory]
    [InlineData("2026-13")]
    [InlineData("")]
    [InlineData("11/2026")]
    public async Task Bad_month_returns_400_validation_problem(string month)
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "finance@dorm.test");

        var res = await client.PostAsJsonAsync("/api/invoices/generate", new { month });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").ValueKind.Should().Be(JsonValueKind.Object);
    }

    [DockerFact]
    public async Task Current_month_returns_400_with_rule_code()
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "finance@dorm.test");

        var res = await client.PostAsJsonAsync("/api/invoices/generate", new { month = Dorm.Application.Common.VietnamTime.Today(TimeProvider.System).ToString("yyyy-MM") });

        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ruleCode").GetString().Should().Be("BR-25");
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dorm.Application.Common;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Billing;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Tests.Billing;

/// <summary>
/// BillingSeed (D-89) va kich ban demo: import docs/xml-samples/valid.xml, sinh hoa don thang 11/2026,
/// kiem tay phong A101 (X 1.680.000 d, Y 840.000 d).
/// </summary>
public class BillingSeedTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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

    private static string SamplePath(string file)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Dorm.sln"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "docs", "xml-samples", file);
    }

    [DockerFact]
    public async Task Seed_then_import_valid_xml_and_generate_november_matches_manual_check()
    {
        await using var factory = CreateFactory();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var today = VietnamTime.Today(TimeProvider.System);
            var invoices = await db.Invoices.AsNoTracking().ToListAsync();

            invoices.Should().Contain(i => i.Status == InvoiceStatus.Paid);
            invoices.Should().Contain(i => i.Status == InvoiceStatus.PartiallyPaid);
            invoices.Should().Contain(i => i.Status == InvoiceStatus.Cancelled);
            invoices.Should().Contain(i => i.Status == InvoiceStatus.Unpaid && i.DueDate < today, "co hoa don qua han");
            invoices.Should().Contain(i => i.Status == InvoiceStatus.Unpaid && i.DueDate >= today, "hoa don thang 11 con han");
            invoices.Should().Contain(i => i.InvoiceNo.EndsWith("-2"), "hoa don sinh lai sau khi huy (D-74)");
            (await db.Payments.AnyAsync(p => p.Method == PaymentMethod.BankTransfer && p.ReferenceNo != null)).Should().BeTrue();

            // A101, A102, B101 chua co chi so thang 11 (de import valid.xml)
            var november = new DateOnly(2026, 11, 1);
            (await db.UtilityReadings.AnyAsync(r => r.Month == november && BillingSeed.XmlSampleRooms.Contains(r.Room.RoomNumber)))
                .Should().BeFalse();

            // Chay lai seed khong tao them gi
            var count = invoices.Count;
            await BillingSeed.SeedAsync(scope.ServiceProvider);
            (await db.Invoices.CountAsync()).Should().Be(count);
        }

        var staff = await LoginAsync(factory, "staff@dorm.test");
        using (var form = new MultipartFormDataContent())
        {
            var file = new ByteArrayContent(await File.ReadAllBytesAsync(SamplePath("valid.xml")));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
            form.Add(file, "file", "valid.xml");
            var import = await staff.PostAsync("/api/readings/import", form);
            import.StatusCode.Should().Be(HttpStatusCode.OK, await import.Content.ReadAsStringAsync());
        }

        var finance = await LoginAsync(factory, "finance@dorm.test");
        var generate = await finance.PostAsJsonAsync("/api/invoices/generate", new { month = "2026-11" });
        generate.StatusCode.Should().Be(HttpStatusCode.OK, await generate.Content.ReadAsStringAsync());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var a101 = await db.Invoices.AsNoTracking().Include(i => i.Resident)
                .Where(i => i.Month == new DateOnly(2026, 11, 1) && i.Room.RoomNumber == "A101" && i.Status != InvoiceStatus.Cancelled)
                .ToListAsync();

            a101.Should().HaveCount(2);
            a101.Single(i => i.Resident.Email == "resident@dorm.test").TotalAmount.Should().Be(1_680_000);
            a101.Single(i => i.Resident.Email == "billing.y@dorm.test").TotalAmount.Should().Be(840_000);
        }
    }
}

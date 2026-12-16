using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Tests.Billing;

/// <summary>UC10 qua HTTP: phan quyen, upload multipart, loi File cung dinh dang errors[].</summary>
public class ReadingImportApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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

    private static MultipartFormDataContent Upload(byte[] bytes, string fileName)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        form.Add(file, "file", fileName);
        return form;
    }

    private static async Task<JsonElement> ErrorsAsync(HttpResponseMessage res)
    {
        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("errors");
    }

    [DockerFact]
    public async Task Resident_cannot_import()
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "resident@dorm.test");

        var res = await client.PostAsync("/api/readings/import", Upload("<x/>"u8.ToArray(), "a.xml"));

        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [DockerFact]
    public async Task Missing_file_wrong_extension_and_too_large_return_File_errors()
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "staff@dorm.test");

        // Form co field khac nhung khong co "file" (multipart rong hoan toan bi framework tu choi khi doc form)
        var noFile = new MultipartFormDataContent { { new StringContent("x"), "note" } };
        var missing = await ErrorsAsync(await client.PostAsync("/api/readings/import", noFile));
        missing[0].GetProperty("stage").GetString().Should().Be("File");

        var wrongExt = await ErrorsAsync(await client.PostAsync("/api/readings/import", Upload("<x/>"u8.ToArray(), "a.txt")));
        wrongExt[0].GetProperty("stage").GetString().Should().Be("File");

        var tooLarge = await ErrorsAsync(await client.PostAsync("/api/readings/import",
            Upload(new byte[Dorm.Application.Modules.Billing.Services.ReadingImportService.MaxBytes + 1], "big.xml")));
        tooLarge[0].GetProperty("stage").GetString().Should().Be("File");
    }

    [DockerFact]
    public async Task Staff_imports_valid_file_and_gets_imported_count()
    {
        await using var factory = CreateFactory();
        var client = await LoginAsync(factory, "staff@dorm.test");

        var month = DateTime.UtcNow.AddMonths(-1).ToString("yyyy-MM");
        var first = DateOnly.ParseExact(month + "-01", "yyyy-MM-dd");
        string buildingCode;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.Tariffs.AnyAsync(t => t.UtilityType == UtilityType.Electricity && t.EffectiveFrom <= first && (t.EffectiveTo == null || t.EffectiveTo >= first)))
                db.Tariffs.Add(new Tariff { Code = "E-API", UtilityType = UtilityType.Electricity, UnitPrice = 3500, EffectiveFrom = new(2026, 1, 1) });
            buildingCode = "B" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            var building = new Building { Code = buildingCode, Name = "Api test" };
            db.AddRange(building, new Room { Building = building, RoomNumber = "101", Floor = 1, Capacity = 4, MonthlyRentPerPerson = 1_200_000 });
            await db.SaveChangesAsync();
        }

        Tariff tariff;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            tariff = await db.Tariffs.AsNoTracking()
                .Where(t => t.UtilityType == UtilityType.Electricity && t.EffectiveFrom <= first
                            && (t.EffectiveTo == null || t.EffectiveTo >= first))
                .OrderByDescending(t => t.EffectiveFrom).FirstAsync();
        }

        var xml = $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <UtilityReadingBatch xmlns="urn:ssi05:utility-readings:v1">
              <Reading>
                <BuildingCode>{buildingCode}</BuildingCode>
                <RoomNumber>101</RoomNumber>
                <Month>{month}</Month>
                <UtilityType>Electricity</UtilityType>
                <PreviousReading>0</PreviousReading>
                <CurrentReading>50</CurrentReading>
                <Tariff code="{tariff.Code}" unitPrice="{tariff.UnitPrice:0}"/>
                <Reader staffCode="ST001"/>
                <ReadingDate>{month}-20</ReadingDate>
              </Reading>
            </UtilityReadingBatch>
            """;

        var res = await client.PostAsync("/api/readings/import", Upload(Encoding.UTF8.GetBytes(xml), "readings.xml"));

        res.StatusCode.Should().Be(HttpStatusCode.OK, await res.Content.ReadAsStringAsync());
        (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("imported").GetInt32().Should().Be(1);
    }
}

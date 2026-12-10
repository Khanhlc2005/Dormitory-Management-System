using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Billing;

/// <summary>Validator UtilityType: chi nhan ten enum, khong nhan so (review PR #2, diem 1).</summary>
public class TariffValidatorTests
{
    private readonly CreateTariffRequestValidator _validator = new();

    private static CreateTariffRequest Request(string type) =>
        new("ELEC-T", type, 3000, new DateOnly(2030, 1, 1));

    [Theory]
    [InlineData("Electricity")]
    [InlineData("water")]
    public void Accepts_enum_names_case_insensitive(string type) =>
        _validator.Validate(Request(type)).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("5")]
    [InlineData("1")]
    [InlineData("Electricity,Water")]
    [InlineData("Gas")]
    [InlineData("")]
    public void Rejects_numbers_and_unknown_names(string type) =>
        _validator.Validate(Request(type)).IsValid.Should().BeFalse();
}

/// <summary>BR-17 va D-31, chay tren PostgreSQL that (Testcontainers).</summary>
public class TariffServiceTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly Today =
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")).DateTime);

    private async Task<AppDbContext> FreshDbAsync()
    {
        var db = pg.NewContext();
        await db.Database.MigrateAsync();
        await db.Tariffs.ExecuteDeleteAsync();
        return db;
    }

    private static TariffService Service(AppDbContext db) => new(db, TimeProvider.System);

    [DockerFact]
    public async Task BR17_creating_new_tariff_closes_current_one()
    {
        await using var db = await FreshDbAsync();
        db.Tariffs.Add(new Tariff { Code = "ELEC-OLD", UtilityType = UtilityType.Electricity, UnitPrice = 3000, EffectiveFrom = Today.AddMonths(-6) });
        await db.SaveChangesAsync();

        var from = Today.AddDays(10);
        var result = await Service(db).CreateAsync(new CreateTariffRequest("ELEC-NEW", "Electricity", 3500, from));

        result.IsSuccess.Should().BeTrue();
        await using var check = pg.NewContext();
        var old = await check.Tariffs.SingleAsync(t => t.Code == "ELEC-OLD");
        old.EffectiveTo.Should().Be(from.AddDays(-1));
        (await check.Tariffs.SingleAsync(t => t.Code == "ELEC-NEW")).EffectiveTo.Should().BeNull();
    }

    [DockerFact]
    public async Task BR17_effective_from_not_after_current_start_returns_400()
    {
        await using var db = await FreshDbAsync();
        var currentStart = Today.AddDays(30);
        db.Tariffs.Add(new Tariff { Code = "WATER-CUR", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = currentStart });
        await db.SaveChangesAsync();

        var result = await Service(db).CreateAsync(new CreateTariffRequest("WATER-NEW", "Water", 16000, currentStart));

        result.StatusCode.Should().Be(400);
        (await db.Tariffs.CountAsync()).Should().Be(1);
    }

    [DockerFact]
    public async Task D31_effective_from_in_the_past_returns_400()
    {
        await using var db = await FreshDbAsync();

        var result = await Service(db).CreateAsync(new CreateTariffRequest("ELEC-PAST", "Electricity", 3000, Today.AddDays(-1)));

        result.StatusCode.Should().Be(400);
        (await db.Tariffs.CountAsync()).Should().Be(0);
    }
}

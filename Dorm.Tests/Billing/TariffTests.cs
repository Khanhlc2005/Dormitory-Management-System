using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Dorm.Tests.Billing;

/// <summary>Dong ho co dinh: test va service dung chung 1 "hom nay", khong lech khi chay qua nua dem.</summary>
public sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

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

/// <summary>BR-17, D-31, D-33, chay tren PostgreSQL that (Testcontainers).</summary>
public class TariffServiceTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    // 10/12/2026 05:00 UTC = 12:00 gio VN -> "hom nay" luon la 10/12/2026
    private static readonly TimeProvider Clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 5, 0, 0, TimeSpan.Zero));
    private static readonly DateOnly Today = new(2026, 12, 10);

    private async Task<AppDbContext> FreshDbAsync()
    {
        var db = pg.NewContext();
        await db.Database.MigrateAsync();
        await db.Tariffs.ExecuteDeleteAsync();
        return db;
    }

    private static TariffService Service(AppDbContext db) => new(db, Clock);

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
        (await check.Tariffs.SingleAsync(t => t.Code == "ELEC-OLD")).EffectiveTo.Should().Be(from.AddDays(-1));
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

    [DockerFact]
    public async Task Duplicate_code_returns_409()
    {
        await using var db = await FreshDbAsync();
        db.Tariffs.Add(new Tariff { Code = "DUP", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = Today });
        await db.SaveChangesAsync();

        var result = await Service(db).CreateAsync(new CreateTariffRequest("DUP", "Electricity", 3000, Today));

        result.StatusCode.Should().Be(409);
    }

    /// <summary>IsCurrent va CurrentOnly tinh theo ngay hom nay, khong theo EffectiveTo == null (kiem thu giao dien 15/12: ELEC-2026 con hieu luc den 2029-12-31 nhung hien Expired).</summary>
    [DockerFact]
    public async Task IsCurrent_follows_today_not_open_end()
    {
        await using var db = await FreshDbAsync();
        db.Tariffs.AddRange(
            new Tariff { Code = "ELEC-CLOSED", UtilityType = UtilityType.Electricity, UnitPrice = 3000, EffectiveFrom = Today.AddMonths(-6), EffectiveTo = Today.AddYears(3) },
            new Tariff { Code = "ELEC-FUTURE", UtilityType = UtilityType.Electricity, UnitPrice = 3500, EffectiveFrom = Today.AddYears(3).AddDays(1) },
            new Tariff { Code = "WATER-EXPIRED", UtilityType = UtilityType.Water, UnitPrice = 14000, EffectiveFrom = Today.AddMonths(-12), EffectiveTo = Today.AddDays(-1) },
            new Tariff { Code = "WATER-NOW", UtilityType = UtilityType.Water, UnitPrice = 15000, EffectiveFrom = Today });
        await db.SaveChangesAsync();

        var all = (await Service(db).ListAsync(new TariffListQuery { PageSize = 100 })).Items.ToDictionary(t => t.Code, t => t.IsCurrent);

        all["ELEC-CLOSED"].Should().BeTrue("dang hieu luc du da co ngay dong");
        all["ELEC-FUTURE"].Should().BeFalse("chua den ngay hieu luc");
        all["WATER-EXPIRED"].Should().BeFalse("da het han");
        all["WATER-NOW"].Should().BeTrue("bat dau hom nay");

        var current = await Service(db).ListAsync(new TariffListQuery { CurrentOnly = true, PageSize = 100 });
        current.Items.Select(t => t.Code).Should().BeEquivalentTo("ELEC-CLOSED", "WATER-NOW");
    }

    /// <summary>
    /// D-33: hai request tao tariff hien hanh cung loai cung luc. Interceptor chen tariff "doi thu" ngay truoc
    /// SaveChanges (sau buoc kiem tra cua service) -> unique index ux_tariff_current_per_type bao 23505 -> 409.
    /// </summary>
    [DockerFact]
    public async Task Concurrent_current_tariff_unique_violation_returns_409()
    {
        await (await FreshDbAsync()).DisposeAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(pg.ConnectionString)
            .AddInterceptors(new InsertRivalBeforeSave(pg))
            .Options;
        await using var db = new AppDbContext(options);

        var result = await Service(db).CreateAsync(new CreateTariffRequest("ELEC-A", "Electricity", 3000, Today));

        result.StatusCode.Should().Be(409);
        await using var check = pg.NewContext();
        (await check.Tariffs.Select(t => t.Code).ToListAsync()).Should().BeEquivalentTo("ELEC-RIVAL");
    }

    private sealed class InsertRivalBeforeSave(PostgresFixture pg) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            await using var rival = pg.NewContext();
            rival.Tariffs.Add(new Tariff { Code = "ELEC-RIVAL", UtilityType = UtilityType.Electricity, UnitPrice = 2900, EffectiveFrom = Today });
            await rival.SaveChangesAsync(ct);
            return result;
        }
    }
}

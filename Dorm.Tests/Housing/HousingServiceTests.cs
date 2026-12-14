using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Tests.Housing;

/// <summary>Dong ho co dinh cho test Housing: 10/12/2026 05:00 UTC = 12:00 gio VN -> "hom nay" = 10/12/2026.</summary>
public sealed class HousingTestClock : TimeProvider
{
    public static readonly DateOnly Today = new(2026, 12, 10);
    public override DateTimeOffset GetUtcNow() => new(2026, 12, 10, 5, 0, 0, TimeSpan.Zero);
}

/// <summary>
/// BR-01, 02, 04, 05, 06 tren PostgreSQL that (Testcontainers). Moi test tu tao toa/phong rieng (ma ngau nhien)
/// nen khong phu thuoc thu tu chay va khong phu thuoc du lieu cua module khac.
/// </summary>
public class HousingServiceTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly TimeProvider Clock = new HousingTestClock();
    private static readonly DateOnly Today = HousingTestClock.Today;

    private async Task<AppDbContext> DbAsync()
    {
        var db = pg.NewContext();
        await db.Database.MigrateAsync();
        return db;
    }

    private static BuildingService Buildings(AppDbContext db) => new(db, Clock,
        new BuildingListQueryValidator(), new CreateBuildingRequestValidator(), new UpdateBuildingRequestValidator());
    private static RoomService Rooms(AppDbContext db) => new(db, Clock,
        new RoomListQueryValidator(), new CreateRoomRequestValidator(), new UpdateRoomRequestValidator());
    private static BedService Beds(AppDbContext db) => new(db, Clock,
        new BedListQueryValidator(), new CreateBedRequestValidator(), new UpdateBedRequestValidator());

    private static string NewCode() => "T" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    /// <summary>Tao 1 toa + 1 phong (Capacity) + so giuong cho truoc.</summary>
    private static async Task<(Building Building, Room Room, List<Bed> Beds)> ArrangeRoomAsync(
        AppDbContext db, int capacity = 4, int beds = 0)
    {
        var building = new Building { Code = NewCode(), Name = "Toa test" };
        var room = new Room { Building = building, RoomNumber = "R101", Floor = 1, Capacity = capacity, MonthlyRentPerBed = 1_000_000 };
        var bedList = Enumerable.Range(1, beds).Select(i => new Bed { Room = room, BedCode = $"R101-{i}" }).ToList();
        db.AddRange(bedList);
        db.Add(room);
        await db.SaveChangesAsync();
        return (building, room, bedList);
    }

    private static async Task<Contract> AddContractAsync(AppDbContext db, Bed bed, DateOnly start, DateOnly end,
        ContractStatus status = ContractStatus.Active)
    {
        var code = NewCode();
        var user = new AppUser { UserName = $"{code}@dorm.test", Email = $"{code}@dorm.test", FullName = "Sinh vien gia" };
        var resident = new Resident
        {
            User = user, StudentCode = code, FullName = "Sinh vien gia", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = $"{code}@dorm.test", Status = ResidentStatus.Approved,
        };
        var contract = new Contract
        {
            Resident = resident, BedId = bed.Id, StartDate = start, EndDate = end,
            MonthlyRent = 1_000_000, Status = status,
            TerminatedAt = status == ContractStatus.Terminated ? end : null,
        };
        db.Add(contract);
        await db.SaveChangesAsync();
        return contract;
    }

    private static async Task ShouldViolate(Func<Task> act, string ruleCode)
    {
        var ex = (await act.Should().ThrowAsync<HousingException>()).Which;
        ex.StatusCode.Should().Be(409);
        ex.RuleCode.Should().Be(ruleCode);
    }

    // ---------- BR-01 ----------

    [DockerFact]
    public async Task BR01_AddBed_WhenAtCapacity_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room, _) = await ArrangeRoomAsync(db, capacity: 2, beds: 1);

        var second = await Beds(db).CreateAsync(room.Id, new CreateBedRequest("R101-2"));
        second.IsOccupied.Should().BeFalse();

        await ShouldViolate(() => Beds(db).CreateAsync(room.Id, new CreateBedRequest("R101-3")), "BR-01");
        (await db.Beds.CountAsync(b => b.RoomId == room.Id)).Should().Be(2);
    }

    [DockerFact]
    public async Task BR01_CreateRoom_WithCapacityZero_IsValidationError()
    {
        await using var db = await DbAsync();
        var (building, _, _) = await ArrangeRoomAsync(db);

        await Rooms(db).Invoking(s => s.CreateAsync(new CreateRoomRequest(building.Id, "R999", 9, 0, 1_000_000)))
            .Should().ThrowAsync<ValidationException>();
    }

    // ---------- BR-02 ----------

    [DockerFact]
    public async Task BR02_ReduceCapacity_BelowBedCount_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room, _) = await ArrangeRoomAsync(db, capacity: 4, beds: 3);

        await ShouldViolate(() => Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 2, 1_000_000, true)), "BR-02");

        // Bang dung so giuong thi duoc.
        await using var db2 = pg.NewContext();
        (await Rooms(db2).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 3, 1_000_000, true))).Capacity.Should().Be(3);
    }

    // ---------- BR-04 ----------

    [DockerFact]
    public async Task BR04_SetMaintenance_WhenContractCoversToday_Returns409()
    {
        await using var db = await DbAsync();
        var (_, _, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddMonths(-1), Today); // ngay cuoi = hom nay

        await ShouldViolate(() => Beds(db).UpdateAsync(beds[0].Id, new UpdateBedRequest("R101-1", "Maintenance")), "BR-04");
    }

    [DockerFact]
    public async Task BR04_SetMaintenance_WhenContractStartsInFuture_Returns409()
    {
        await using var db = await DbAsync();
        var (_, _, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddDays(1), Today.AddMonths(3));

        await ShouldViolate(() => Beds(db).UpdateAsync(beds[0].Id, new UpdateBedRequest("R101-1", "Maintenance")), "BR-04");
    }

    [DockerFact]
    public async Task BR04_SetMaintenance_WhenContractEndedOrTerminated_IsAllowed()
    {
        await using var db = await DbAsync();
        var (_, _, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddMonths(-3), Today.AddMonths(-2));
        await AddContractAsync(db, beds[0], Today.AddMonths(-1), Today.AddDays(-1), ContractStatus.Terminated);

        var dto = await Beds(db).UpdateAsync(beds[0].Id, new UpdateBedRequest("R101-1", "Maintenance"));
        dto.Status.Should().Be("Maintenance");
    }

    // ---------- BR-05 (ca PUT va DELETE, bay so 5) ----------

    [DockerFact]
    public async Task BR05_DeactivateRoom_ViaPut_WithActiveContract_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddMonths(1), Today.AddMonths(2)); // tuong lai: EndDate >= hom nay

        await ShouldViolate(() => Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 4, 1_000_000, false)), "BR-05");
    }

    [DockerFact]
    public async Task BR05_DeleteRoom_WithActiveContract_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddMonths(-1), Today);

        await ShouldViolate(() => Rooms(db).DeleteAsync(room.Id), "BR-05");
    }

    [DockerFact]
    public async Task BR05_DeactivateBuilding_ViaPut_And_Delete_WithActiveContract_Returns409()
    {
        await using var db = await DbAsync();
        var (building, _, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddMonths(-1), Today.AddMonths(1));

        await ShouldViolate(() => Buildings(db).UpdateAsync(building.Id,
            new UpdateBuildingRequest(building.Code, "Toa test", null, false)), "BR-05");
        await ShouldViolate(() => Buildings(db).DeleteAsync(building.Id), "BR-05");
    }

    [DockerFact]
    public async Task BR05_Deactivate_WhenContractsEndedOrTerminated_IsAllowed()
    {
        await using var db = await DbAsync();
        var (building, room, beds) = await ArrangeRoomAsync(db, beds: 2);
        await AddContractAsync(db, beds[0], Today.AddMonths(-2), Today.AddDays(-1));
        await AddContractAsync(db, beds[1], Today.AddMonths(-1), Today.AddDays(-1), ContractStatus.Terminated);

        (await Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 4, 1_000_000, false))).IsActive.Should().BeFalse();
        await Buildings(db).DeleteAsync(building.Id);

        await using var check = pg.NewContext();
        (await check.Buildings.SingleAsync(b => b.Id == building.Id)).IsActive.Should().BeFalse("toa co phong -> vo hieu hoa, khong xoa cung");
    }

    [DockerFact]
    public async Task BR05_CreateRoom_InDeactivatedBuilding_Returns409()
    {
        await using var db = await DbAsync();
        var (building, _, _) = await ArrangeRoomAsync(db);
        building.IsActive = false;
        await db.SaveChangesAsync();

        await ShouldViolate(() => Rooms(db).CreateAsync(new CreateRoomRequest(building.Id, "R102", 1, 4, 1_000_000)), "BR-05");
        (await db.Rooms.CountAsync(r => r.BuildingId == building.Id)).Should().Be(1);
    }

    // ---------- BR-06 ----------

    [DockerTheory]
    [InlineData(-10, 10, true)]   // dang o
    [InlineData(0, 30, true)]     // hom nay la ngay dau
    [InlineData(-30, 0, true)]    // hom nay la ngay cuoi
    [InlineData(1, 30, false)]    // chua bat dau
    [InlineData(-30, -1, false)]  // da het han hom qua
    public async Task BR06_IsOccupied_ComputedFromContractToday(int startOffset, int endOffset, bool expected)
    {
        await using var db = await DbAsync();
        var (_, room, beds) = await ArrangeRoomAsync(db, beds: 2);
        await AddContractAsync(db, beds[0], Today.AddDays(startOffset), Today.AddDays(endOffset));

        var detail = await Rooms(db).GetAsync(room.Id);
        detail.Beds.Single(b => b.Id == beds[0].Id).IsOccupied.Should().Be(expected);
        detail.Beds.Single(b => b.Id == beds[1].Id).IsOccupied.Should().BeFalse();
    }

    [DockerTheory]
    [InlineData(-1, false)] // cham dut hom qua
    [InlineData(0, true)]   // ngay terminatedAt van con o (BR-15, D-90)
    public async Task BR06_TerminatedContract_OccupiesBedOnlyUntilItsCutEndDate(int endOffset, bool expected)
    {
        await using var db = await DbAsync();
        var (_, room, beds) = await ArrangeRoomAsync(db, beds: 1);
        await AddContractAsync(db, beds[0], Today.AddDays(-10), Today.AddDays(endOffset), ContractStatus.Terminated);

        (await Rooms(db).GetAsync(room.Id)).Beds.Single().IsOccupied.Should().Be(expected);
    }

    // ---------- isAvailable (D-07, BR-11) ----------

    [DockerFact]
    public async Task BedList_IsAvailable_UsesInclusiveOverlap_AndMaintenance()
    {
        await using var db = await DbAsync();
        var (_, room, beds) = await ArrangeRoomAsync(db, beds: 3);
        await AddContractAsync(db, beds[0], new(2027, 1, 1), new(2027, 1, 31));
        beds[2].Status = BedStatus.Maintenance;
        await db.SaveChangesAsync();

        var sameLastDay = await Beds(db).ListAsync(room.Id, new BedListQuery { From = new(2027, 1, 31), To = new(2027, 2, 28) });
        sameLastDay.Single(b => b.Id == beds[0].Id).IsAvailable.Should().BeFalse("trung dung ngay cuoi la trung");
        sameLastDay.Single(b => b.Id == beds[1].Id).IsAvailable.Should().BeTrue();
        sameLastDay.Single(b => b.Id == beds[2].Id).IsAvailable.Should().BeFalse("giuong Maintenance");

        var adjacent = await Beds(db).ListAsync(room.Id, new BedListQuery { From = new(2027, 2, 1), To = new(2027, 2, 28) });
        adjacent.Single(b => b.Id == beds[0].Id).IsAvailable.Should().BeTrue("ke sau khong trung");

        var noRange = await Beds(db).ListAsync(room.Id, new BedListQuery());
        noRange.Should().OnlyContain(b => b.IsAvailable == null);
    }

    [DockerFact]
    public async Task BedList_InactiveRoom_IsNeverAvailable()
    {
        await using var db = await DbAsync();
        var (_, room, _) = await ArrangeRoomAsync(db, beds: 1);
        room.IsActive = false;
        await db.SaveChangesAsync();

        var list = await Beds(db).ListAsync(room.Id, new BedListQuery { From = Today, To = Today.AddDays(30) });
        list.Single().IsAvailable.Should().BeFalse();
    }

    // ---------- Quy uoc xoa (D-05), trung, 404 ----------

    [DockerFact]
    public async Task Delete_RoomWithoutBeds_IsHardDelete_RoomWithBeds_IsDeactivated()
    {
        await using var db = await DbAsync();
        var (_, empty, _) = await ArrangeRoomAsync(db);
        var (_, withBeds, _) = await ArrangeRoomAsync(db, beds: 1);

        await Rooms(db).DeleteAsync(empty.Id);
        await Rooms(db).DeleteAsync(withBeds.Id);

        await using var check = pg.NewContext();
        (await check.Rooms.AnyAsync(r => r.Id == empty.Id)).Should().BeFalse();
        (await check.Rooms.SingleAsync(r => r.Id == withBeds.Id)).IsActive.Should().BeFalse();
    }

    [DockerFact]
    public async Task Delete_BedWithAnyContract_Returns409_WithoutContract_Deletes()
    {
        await using var db = await DbAsync();
        var (_, _, beds) = await ArrangeRoomAsync(db, beds: 2);
        await AddContractAsync(db, beds[0], Today.AddMonths(-3), Today.AddMonths(-2)); // da het han van chan xoa

        var ex = (await Beds(db).Invoking(s => s.DeleteAsync(beds[0].Id)).Should().ThrowAsync<HousingException>()).Which;
        ex.StatusCode.Should().Be(409);
        await Beds(db).DeleteAsync(beds[1].Id);
        (await db.Beds.AnyAsync(b => b.Id == beds[1].Id)).Should().BeFalse();
    }

    [DockerFact]
    public async Task Duplicate_codes_return_409_and_missing_ids_return_404()
    {
        await using var db = await DbAsync();
        var (building, room, _) = await ArrangeRoomAsync(db, beds: 1);

        (await Buildings(db).Invoking(s => s.CreateAsync(new CreateBuildingRequest(building.Code, "Trung", null)))
            .Should().ThrowAsync<HousingException>()).Which.StatusCode.Should().Be(409);
        (await Rooms(db).Invoking(s => s.CreateAsync(new CreateRoomRequest(building.Id, "R101", 1, 4, 1_000_000)))
            .Should().ThrowAsync<HousingException>()).Which.StatusCode.Should().Be(409);
        (await Beds(db).Invoking(s => s.CreateAsync(room.Id, new CreateBedRequest("R101-1")))
            .Should().ThrowAsync<HousingException>()).Which.StatusCode.Should().Be(409);

        (await Rooms(db).Invoking(s => s.GetAsync(int.MaxValue)).Should().ThrowAsync<HousingException>())
            .Which.StatusCode.Should().Be(404);
        (await Beds(db).Invoking(s => s.ListAsync(int.MaxValue, new BedListQuery())).Should().ThrowAsync<HousingException>())
            .Which.StatusCode.Should().Be(404);
    }

    // ---------- Danh sach ----------

    [DockerFact]
    public async Task BuildingList_SearchSortPage_ReturnsPagedResult()
    {
        await using var db = await DbAsync();
        var prefix = NewCode();
        foreach (var suffix in new[] { "B", "A", "C" })
            db.Buildings.Add(new Building { Code = $"{prefix}-{suffix}", Name = $"Toa {suffix}" });
        await db.SaveChangesAsync();

        var page1 = await Buildings(db).ListAsync(new BuildingListQuery { Search = prefix, Sort = "code", Order = "desc", Page = 1, PageSize = 2 });
        page1.TotalCount.Should().Be(3);
        page1.Items.Select(b => b.Code).Should().Equal($"{prefix}-C", $"{prefix}-B");

        var page2 = await Buildings(db).ListAsync(new BuildingListQuery { Search = prefix, Sort = "code", Order = "desc", Page = 2, PageSize = 2 });
        page2.Items.Select(b => b.Code).Should().Equal($"{prefix}-A");
    }

    // Codes reject % and _ (D-52), so the building name and a directly inserted room number carry them.
    [DockerTheory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("\\")]
    public async Task List_Search_TreatsLikeWildcardsLiterally(string wildcard)
    {
        await using var db = await DbAsync();
        var prefix = NewCode();
        var match = new Building { Code = $"{prefix}-1", Name = $"{prefix}{wildcard}X" };
        var other = new Building { Code = $"{prefix}-2", Name = $"{prefix}ZX" };
        db.AddRange(match, other);
        db.AddRange(
            new Room { Building = match, RoomNumber = $"R{wildcard}1", Floor = 1, Capacity = 1, MonthlyRentPerBed = 1_000_000 },
            new Room { Building = match, RoomNumber = "RZ1", Floor = 1, Capacity = 1, MonthlyRentPerBed = 1_000_000 });
        await db.SaveChangesAsync();

        var buildings = await Buildings(db).ListAsync(new BuildingListQuery { Search = $"{prefix}{wildcard}" });
        buildings.Items.Should().ContainSingle().Which.Id.Should().Be(match.Id);

        var rooms = await Rooms(db).ListAsync(new RoomListQuery { BuildingId = match.Id, Search = wildcard });
        rooms.Items.Should().ContainSingle().Which.RoomNumber.Should().Be($"R{wildcard}1");
    }

    [DockerFact]
    public async Task RoomList_FiltersByBuilding_AndCountsBeds()
    {
        await using var db = await DbAsync();
        var (building, room, _) = await ArrangeRoomAsync(db, beds: 3);

        var result = await Rooms(db).ListAsync(new RoomListQuery { BuildingId = building.Id });
        result.Items.Should().ContainSingle().Which.Should().Match<RoomDto>(r => r.Id == room.Id && r.BedCount == 3);

        var b = await Buildings(db).GetAsync(building.Id);
        (b.TotalRooms, b.TotalBeds).Should().Be((1, 3));
    }
}

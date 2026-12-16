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
/// BR-01, 02, 05, 06 (D-99) tren PostgreSQL that (Testcontainers). Moi test tu tao toa/phong rieng (ma ngau nhien)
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

    private static string NewCode() => "T" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    /// <summary>Tao 1 toa + 1 phong voi Capacity cho truoc.</summary>
    private static async Task<(Building Building, Room Room)> ArrangeRoomAsync(AppDbContext db, int capacity = 4)
    {
        var building = new Building { Code = NewCode(), Name = "Toa test" };
        var room = new Room { Building = building, RoomNumber = "R101", Floor = 1, Capacity = capacity, MonthlyRentPerPerson = 1_000_000 };
        db.Add(room);
        await db.SaveChangesAsync();
        return (building, room);
    }

    private static async Task<Contract> AddContractAsync(AppDbContext db, Room room, DateOnly start, DateOnly end,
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
            Resident = resident, RoomId = room.Id, StartDate = start, EndDate = end,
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
    public async Task BR01_CreateRoom_WithCapacityZero_IsValidationError()
    {
        await using var db = await DbAsync();
        var (building, _) = await ArrangeRoomAsync(db);

        await Rooms(db).Invoking(s => s.CreateAsync(new CreateRoomRequest(building.Id, "R999", 9, 0, 1_000_000)))
            .Should().ThrowAsync<ValidationException>();
    }

    // ---------- BR-02 (D-99) ----------

    [DockerFact]
    public async Task BR02_ReduceCapacity_BelowPeakOfOverlappingContracts_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db, capacity: 4);
        for (var i = 0; i < 3; i++) await AddContractAsync(db, room, Today.AddDays(-10), Today.AddMonths(2));

        await ShouldViolate(() => Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 2, 1_000_000, true)), "BR-02");

        // Bang dung dinh chong nhau thi duoc.
        await using var db2 = pg.NewContext();
        (await Rooms(db2).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 3, 1_000_000, true))).Capacity.Should().Be(3);
    }

    [DockerFact]
    public async Task BR02_ReduceCapacity_IgnoresContractsThatAlreadyEnded()
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db, capacity: 4);
        for (var i = 0; i < 3; i++) await AddContractAsync(db, room, Today.AddMonths(-3), Today.AddDays(-1));

        (await Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 1, 1_000_000, true))).Capacity.Should().Be(1);
    }

    // ---------- BR-05 (ca PUT va DELETE, bay so 5) ----------

    [DockerFact]
    public async Task BR05_DeactivateRoom_ViaPut_WithActiveContract_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db);
        await AddContractAsync(db, room, Today.AddMonths(1), Today.AddMonths(2)); // tuong lai: EndDate >= hom nay

        await ShouldViolate(() => Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 4, 1_000_000, false)), "BR-05");
    }

    [DockerFact]
    public async Task BR05_DeleteRoom_WithActiveContract_Returns409()
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db);
        await AddContractAsync(db, room, Today.AddMonths(-1), Today);

        await ShouldViolate(() => Rooms(db).DeleteAsync(room.Id), "BR-05");
    }

    [DockerFact]
    public async Task BR05_DeactivateBuilding_ViaPut_And_Delete_WithActiveContract_Returns409()
    {
        await using var db = await DbAsync();
        var (building, room) = await ArrangeRoomAsync(db);
        await AddContractAsync(db, room, Today.AddMonths(-1), Today.AddMonths(1));

        await ShouldViolate(() => Buildings(db).UpdateAsync(building.Id,
            new UpdateBuildingRequest(building.Code, "Toa test", null, false)), "BR-05");
        await ShouldViolate(() => Buildings(db).DeleteAsync(building.Id), "BR-05");
    }

    [DockerFact]
    public async Task BR05_Deactivate_WhenContractsEndedOrTerminated_IsAllowed()
    {
        await using var db = await DbAsync();
        var (building, room) = await ArrangeRoomAsync(db);
        await AddContractAsync(db, room, Today.AddMonths(-2), Today.AddDays(-1));
        await AddContractAsync(db, room, Today.AddMonths(-1), Today.AddDays(-1), ContractStatus.Terminated);

        (await Rooms(db).UpdateAsync(room.Id, new UpdateRoomRequest("R101", 1, 4, 1_000_000, false))).IsActive.Should().BeFalse();
        await Buildings(db).DeleteAsync(building.Id);

        await using var check = pg.NewContext();
        (await check.Buildings.SingleAsync(b => b.Id == building.Id)).IsActive.Should().BeFalse("toa co phong -> vo hieu hoa, khong xoa cung");
    }

    [DockerFact]
    public async Task BR05_CreateRoom_InDeactivatedBuilding_Returns409()
    {
        await using var db = await DbAsync();
        var (building, _) = await ArrangeRoomAsync(db);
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
    public async Task BR06_IsOccupied_ComputedFromContractsToday(int startOffset, int endOffset, bool expected)
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db, capacity: 1);
        await AddContractAsync(db, room, Today.AddDays(startOffset), Today.AddDays(endOffset));

        var dto = await Rooms(db).GetAsync(room.Id);
        dto.IsOccupied.Should().Be(expected);
        dto.CurrentOccupants.Should().Be(expected ? 1 : 0);
    }

    [DockerFact]
    public async Task BR06_IsOccupied_MeansFull_NotJustAnyContract()
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db, capacity: 3);
        await AddContractAsync(db, room, Today.AddDays(-5), Today.AddDays(5));
        await AddContractAsync(db, room, Today.AddDays(-5), Today.AddDays(5));

        (await Rooms(db).GetAsync(room.Id)).Should().Match<RoomDto>(r => r.CurrentOccupants == 2 && !r.IsOccupied);

        await AddContractAsync(db, room, Today, Today.AddDays(5));
        (await Rooms(db).GetAsync(room.Id)).Should().Match<RoomDto>(r => r.CurrentOccupants == 3 && r.IsOccupied);
    }

    [DockerTheory]
    [InlineData(-1, false)] // cham dut hom qua
    [InlineData(0, true)]   // ngay terminatedAt van con o (BR-15, D-99)
    public async Task BR06_TerminatedContract_HoldsAPlaceOnlyUntilItsCutEndDate(int endOffset, bool expected)
    {
        await using var db = await DbAsync();
        var (_, room) = await ArrangeRoomAsync(db, capacity: 1);
        await AddContractAsync(db, room, Today.AddDays(-10), Today.AddDays(endOffset), ContractStatus.Terminated);

        (await Rooms(db).GetAsync(room.Id)).IsOccupied.Should().Be(expected);
    }

    // ---------- isAvailable (D-99, BR-11) ----------

    [DockerFact]
    public async Task RoomList_IsAvailable_UsesInclusiveOverlapAndPerDayCapacity()
    {
        await using var db = await DbAsync();
        var (building, room) = await ArrangeRoomAsync(db, capacity: 2);
        await AddContractAsync(db, room, new(2027, 1, 1), new(2027, 1, 31));
        await AddContractAsync(db, room, new(2027, 1, 15), new(2027, 2, 10));

        async Task<RoomDto> Query(DateOnly from, DateOnly to) =>
            (await Rooms(db).ListAsync(new RoomListQuery { BuildingId = building.Id, From = from, To = to })).Items.Single();

        (await Query(new(2027, 1, 20), new(2027, 1, 25))).IsAvailable.Should().BeFalse("hai nguoi o chong nhau, het cho");
        (await Query(new(2027, 1, 1), new(2027, 1, 14))).IsAvailable.Should().BeTrue("moi ngay chi co mot nguoi");
        (await Query(new(2027, 1, 31), new(2027, 2, 5))).IsAvailable.Should().BeFalse("ngay 31/01 con hai nguoi, tinh ca ngay cuoi");
        (await Query(new(2027, 2, 1), new(2027, 2, 28))).IsAvailable.Should().BeTrue("tu 01/02 chi con mot nguoi");

        var noRange = await Rooms(db).ListAsync(new RoomListQuery { BuildingId = building.Id });
        noRange.Items.Should().OnlyContain(r => r.IsAvailable == null);
    }

    [DockerFact]
    public async Task RoomList_AvailableFilter_KeepsOnlyRoomsWithAPlace()
    {
        await using var db = await DbAsync();
        var (building, full) = await ArrangeRoomAsync(db, capacity: 1);
        var free = new Room { BuildingId = building.Id, RoomNumber = "R102", Floor = 1, Capacity = 2, MonthlyRentPerPerson = 1_000_000 };
        db.Add(free);
        await db.SaveChangesAsync();
        await AddContractAsync(db, full, Today, Today.AddMonths(2));

        var result = await Rooms(db).ListAsync(new RoomListQuery
        {
            BuildingId = building.Id, From = Today, To = Today.AddMonths(1), Available = true,
        });

        result.Items.Should().ContainSingle().Which.Id.Should().Be(free.Id);
        result.TotalCount.Should().Be(1);
    }

    [DockerFact]
    public async Task RoomList_InactiveRoom_IsNeverAvailable()
    {
        await using var db = await DbAsync();
        var (building, room) = await ArrangeRoomAsync(db);
        room.IsActive = false;
        await db.SaveChangesAsync();

        var list = await Rooms(db).ListAsync(new RoomListQuery { BuildingId = building.Id, From = Today, To = Today.AddDays(30) });
        list.Items.Single().IsAvailable.Should().BeFalse();
    }

    [DockerTheory]
    [InlineData(true, false, false)]  // chi co from
    [InlineData(false, true, false)]  // chi co to
    public async Task RoomList_FromAndTo_MustComeTogether(bool hasFrom, bool hasTo, bool valid)
    {
        await using var db = await DbAsync();
        var query = new RoomListQuery { From = hasFrom ? Today : null, To = hasTo ? Today : null };

        (await ((Func<Task>)(() => Rooms(db).ListAsync(query))).Should().ThrowAsync<ValidationException>()).Which.Should().NotBeNull();
        valid.Should().BeFalse();
    }

    // ---------- Quy uoc xoa (D-05), trung, 404 ----------

    [DockerFact]
    public async Task Delete_RoomWithoutContracts_IsHardDelete_RoomWithContract_IsDeactivated()
    {
        await using var db = await DbAsync();
        var (_, empty) = await ArrangeRoomAsync(db);
        var (_, used) = await ArrangeRoomAsync(db);
        await AddContractAsync(db, used, Today.AddMonths(-3), Today.AddMonths(-2));

        await Rooms(db).DeleteAsync(empty.Id);
        await Rooms(db).DeleteAsync(used.Id);

        await using var check = pg.NewContext();
        (await check.Rooms.AnyAsync(r => r.Id == empty.Id)).Should().BeFalse();
        (await check.Rooms.SingleAsync(r => r.Id == used.Id)).IsActive.Should().BeFalse();
    }

    [DockerFact]
    public async Task Duplicate_codes_return_409_and_missing_ids_return_404()
    {
        await using var db = await DbAsync();
        var (building, room) = await ArrangeRoomAsync(db);

        (await Buildings(db).Invoking(s => s.CreateAsync(new CreateBuildingRequest(building.Code, "Trung", null)))
            .Should().ThrowAsync<HousingException>()).Which.StatusCode.Should().Be(409);
        (await Rooms(db).Invoking(s => s.CreateAsync(new CreateRoomRequest(building.Id, "R101", 1, 4, 1_000_000)))
            .Should().ThrowAsync<HousingException>()).Which.StatusCode.Should().Be(409);

        (await Rooms(db).Invoking(s => s.GetAsync(int.MaxValue)).Should().ThrowAsync<HousingException>())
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
            new Room { Building = match, RoomNumber = $"R{wildcard}1", Floor = 1, Capacity = 1, MonthlyRentPerPerson = 1_000_000 },
            new Room { Building = match, RoomNumber = "RZ1", Floor = 1, Capacity = 1, MonthlyRentPerPerson = 1_000_000 });
        await db.SaveChangesAsync();

        var buildings = await Buildings(db).ListAsync(new BuildingListQuery { Search = $"{prefix}{wildcard}" });
        buildings.Items.Should().ContainSingle().Which.Id.Should().Be(match.Id);

        var rooms = await Rooms(db).ListAsync(new RoomListQuery { BuildingId = match.Id, Search = wildcard });
        rooms.Items.Should().ContainSingle().Which.RoomNumber.Should().Be($"R{wildcard}1");
    }

    [DockerFact]
    public async Task RoomList_FiltersByBuilding_AndSumsCapacity()
    {
        await using var db = await DbAsync();
        var (building, room) = await ArrangeRoomAsync(db, capacity: 3);
        await AddContractAsync(db, room, Today.AddDays(-1), Today.AddDays(30));

        var result = await Rooms(db).ListAsync(new RoomListQuery { BuildingId = building.Id });
        result.Items.Should().ContainSingle().Which.Should().Match<RoomDto>(r => r.Id == room.Id && r.CurrentOccupants == 1 && !r.IsOccupied);

        var b = await Buildings(db).GetAsync(building.Id);
        (b.TotalRooms, b.TotalCapacity).Should().Be((1, 3));
    }
}

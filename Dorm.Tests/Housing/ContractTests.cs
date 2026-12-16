using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Tests.Housing;

/// <summary>Du lieu dung chung cho test hop dong: moi lan goi tao toa/phong/cu dan rieng (ma ngau nhien).</summary>
internal static class ContractData
{
    public static string NewCode() => "C" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    public static async Task<Room> RoomAsync(AppDbContext db, int capacity = 4)
    {
        var room = new Room
        {
            Building = new Building { Code = NewCode(), Name = "Toa test" },
            RoomNumber = "R101", Floor = 1, Capacity = capacity, MonthlyRentPerPerson = 1_000_000,
        };
        db.Add(room);
        await db.SaveChangesAsync();
        return room;
    }

    public static async Task<Resident> ResidentAsync(AppDbContext db, ResidentStatus status = ResidentStatus.Approved)
    {
        var code = NewCode();
        var email = $"{code.ToLowerInvariant()}@dorm.test";
        var resident = new Resident
        {
            User = new AppUser { UserName = email, Email = email, FullName = "Sinh vien gia" },
            StudentCode = code, FullName = "Sinh vien gia", DateOfBirth = new(2005, 1, 1),
            Phone = "0900000000", Email = email, Status = status,
        };
        db.Add(resident);
        await db.SaveChangesAsync();
        return resident;
    }
}

/// <summary>BR-05, 09, 11, 12, 13, 15, 16 (D-99) o tang service, "hom nay" = 10/12/2026.</summary>
public class ContractServiceTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateOnly Today = HousingTestClock.Today;
    private static readonly ResidentCaller Admin = new(1, false);

    private sealed class NoAudit : ICurrentUserAccessor
    {
        public int? UserId => null;
        public string? IpAddress => null;
        public string? CurrentAction => null;
        public IDisposable BeginAction(string actionName) => new MemoryStream();
    }

    private async Task<AppDbContext> DbAsync()
    {
        var db = pg.NewContext();
        await db.Database.MigrateAsync();
        return db;
    }

    private static ContractService Contracts(AppDbContext db) => new(db, new NoAudit(), new HousingTestClock(),
        new ContractListQueryValidator(), new CreateContractRequestValidator(), new TerminateContractRequestValidator());

    private static DateOnly D(string value) => DateOnly.Parse(value);

    private static async Task ShouldViolate(Func<Task> act, string ruleCode) =>
        (await act.Should().ThrowAsync<BusinessRuleException>()).Which.RuleCode.Should().Be(ruleCode);

    /// <summary>Phong Capacity 1 da co mot hop dong [2026-11-01, 2026-11-30].</summary>
    private static async Task<(Room Room, ContractDto Existing)> FullRoomAsync(AppDbContext db)
    {
        var room = await ContractData.RoomAsync(db, capacity: 1);
        var resident = await ContractData.ResidentAsync(db);
        var existing = await Contracts(db).CreateAsync(new(resident.Id, room.Id, D("2026-11-01"), D("2026-11-30")));
        return (room, existing);
    }

    [DockerTheory]
    [InlineData("2026-10-01", "2026-11-01", false)] // trung dung ngay dau
    [InlineData("2026-11-30", "2026-12-31", false)] // trung dung ngay cuoi
    [InlineData("2026-11-10", "2026-11-20", false)] // long ben trong
    [InlineData("2026-10-01", "2026-12-31", false)] // bao trum
    [InlineData("2026-10-01", "2026-10-31", true)]  // ke truoc
    [InlineData("2026-12-01", "2026-12-31", true)]  // ke sau
    public async Task BR11_a_full_room_rejects_overlapping_periods(string start, string end, bool allowed)
    {
        await using var db = await DbAsync();
        var (room, _) = await FullRoomAsync(db);
        var other = await ContractData.ResidentAsync(db);

        Func<Task> act = () => Contracts(db).CreateAsync(new(other.Id, room.Id, D(start), D(end)));

        if (allowed) await act.Should().NotThrowAsync();
        else await ShouldViolate(act, "BR-11");
    }

    [DockerFact]
    public async Task BR11_counts_per_day_not_per_overlapping_contract()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db, capacity: 2);
        var service = Contracts(db);
        // Hai hop dong ke nhau, moi ngay chi co 1 nguoi: hop dong thu ba bao tru ca hai van hop le.
        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, D("2026-11-01"), D("2026-11-30")));
        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, D("2026-12-01"), D("2026-12-31")));

        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, D("2026-11-01"), D("2026-12-31")));

        // Gio moi ngay co 2 nguoi: nguoi thu tu khong vao duoc o bat ky ngay nao.
        var fourth = await ContractData.ResidentAsync(db);
        await ShouldViolate(() => service.CreateAsync(new(fourth.Id, room.Id, D("2026-11-15"), D("2026-11-16"))), "BR-11");
        await ShouldViolate(() => service.CreateAsync(new(fourth.Id, room.Id, D("2026-12-31"), D("2027-01-10"))), "BR-11");
        await service.CreateAsync(new(fourth.Id, room.Id, D("2027-01-01"), D("2027-01-10")));
    }

    [DockerFact]
    public async Task BR11_room_with_capacity_n_takes_exactly_n_residents_per_day()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db, capacity: 3);
        var service = Contracts(db);
        for (var i = 0; i < 3; i++)
            await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, Today, Today.AddMonths(3)));

        var extra = await ContractData.ResidentAsync(db);
        await ShouldViolate(() => service.CreateAsync(new(extra.Id, room.Id, Today, Today.AddMonths(1))), "BR-11");

        var rooms = new RoomService(db, new HousingTestClock(), new RoomListQueryValidator(),
            new CreateRoomRequestValidator(), new UpdateRoomRequestValidator());
        (await rooms.GetAsync(room.Id)).Should().Match<RoomDto>(r => r.CurrentOccupants == 3 && r.IsOccupied);
    }

    [DockerFact]
    public async Task BR12_same_resident_cannot_hold_two_rooms_in_the_same_period()
    {
        await using var db = await DbAsync();
        var (_, existing) = await FullRoomAsync(db);
        var other = await ContractData.RoomAsync(db);

        await ShouldViolate(() => Contracts(db).CreateAsync(new(existing.ResidentId, other.Id, D("2026-11-30"), D("2027-01-31"))), "BR-12");
    }

    [DockerFact]
    public async Task BR13_duration_limits_and_rent_is_copied_at_creation()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db);
        var resident = await ContractData.ResidentAsync(db);
        CreateContractRequest Request(string end) => new(resident.Id, room.Id, D("2027-01-15"), D(end));

        foreach (var bad in new[] { "2027-01-15", "2027-01-14", "2028-01-16" })
            await ((Func<Task>)(() => Contracts(db).CreateAsync(Request(bad)))).Should().ThrowAsync<ValidationException>(bad);

        var created = await Contracts(db).CreateAsync(Request("2028-01-15"));
        created.MonthlyRent.Should().Be(1_000_000);

        room.MonthlyRentPerPerson = 2_000_000;
        await db.SaveChangesAsync();
        (await Contracts(db).GetAsync(created.Id, Admin)).MonthlyRent.Should().Be(1_000_000);
    }

    [DockerTheory]
    [InlineData(ResidentStatus.Pending)]
    [InlineData(ResidentStatus.Rejected)]
    [InlineData(ResidentStatus.Inactive)]
    public async Task BR09_resident_must_be_approved(ResidentStatus status)
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db);
        var resident = await ContractData.ResidentAsync(db, status);

        await ShouldViolate(() => Contracts(db).CreateAsync(new(resident.Id, room.Id, Today, Today.AddMonths(1))), "BR-09");
    }

    [DockerTheory]
    [InlineData("room")]
    [InlineData("building")]
    public async Task BR05_unusable_room_is_rejected(string unusable)
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db);
        var resident = await ContractData.ResidentAsync(db);
        if (unusable == "room") room.IsActive = false;
        if (unusable == "building") room.Building.IsActive = false;
        await db.SaveChangesAsync();

        await ShouldViolate(() => Contracts(db).CreateAsync(new(resident.Id, room.Id, Today, Today.AddMonths(1))), "BR-05");
    }

    [DockerFact]
    public async Task Create_unknown_room_or_resident_is_not_found()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db);
        var resident = await ContractData.ResidentAsync(db);

        await ((Func<Task>)(() => Contracts(db).CreateAsync(new(resident.Id, int.MaxValue, Today, Today.AddMonths(1)))))
            .Should().ThrowAsync<NotFoundException>();
        await ((Func<Task>)(() => Contracts(db).CreateAsync(new(int.MaxValue, room.Id, Today, Today.AddMonths(1)))))
            .Should().ThrowAsync<NotFoundException>();
    }

    [DockerFact]
    public async Task BR15_terminate_cuts_the_end_date_and_frees_the_place_from_the_next_day()
    {
        await using var db = await DbAsync();
        var (room, existing) = await FullRoomAsync(db);
        var service = Contracts(db);
        var next = await ContractData.ResidentAsync(db);

        foreach (var outside in new[] { "2026-10-31", "2026-12-01" })
            await ShouldViolate(() => service.TerminateAsync(existing.Id, new(D(outside), "ly do")), "BR-15");
        await ((Func<Task>)(() => service.TerminateAsync(existing.Id, new(D("2026-11-15"), "  "))))
            .Should().ThrowAsync<ValidationException>();

        var result = await service.TerminateAsync(existing.Id, new(D("2026-11-15"), " chuyen truong "));
        result.Should().BeEquivalentTo(new
        {
            Status = "Terminated", DisplayStatus = "Terminated",
            EndDate = D("2026-11-15"), TerminatedAt = (DateOnly?)D("2026-11-15"), TerminationReason = "chuyen truong",
        });

        await ShouldViolate(() => service.TerminateAsync(existing.Id, new(D("2026-11-10"), "lan hai")), "BR-15");
        await ShouldViolate(() => service.CreateAsync(new(next.Id, room.Id, D("2026-11-15"), D("2026-12-31"))), "BR-11");
        await service.CreateAsync(new(next.Id, room.Id, D("2026-11-16"), D("2026-12-31")));
    }

    [DockerFact]
    public async Task BR15_terminate_on_the_start_date_is_allowed()
    {
        await using var db = await DbAsync();
        var (_, existing) = await FullRoomAsync(db);

        var result = await Contracts(db).TerminateAsync(existing.Id, new(existing.StartDate, "khong den o"));

        result.EndDate.Should().Be(existing.StartDate);
    }

    [DockerFact]
    public async Task BR15_future_termination_keeps_the_place_taken_until_the_cut_date()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db, capacity: 1);
        var resident = await ContractData.ResidentAsync(db);
        var service = Contracts(db);
        var created = await service.CreateAsync(new(resident.Id, room.Id, Today.AddMonths(-1), Today.AddMonths(3)));
        await service.TerminateAsync(created.Id, new(Today.AddDays(10), "bao truoc"));

        var rooms = new RoomService(db, new HousingTestClock(), new RoomListQueryValidator(),
            new CreateRoomRequestValidator(), new UpdateRoomRequestValidator());
        var during = await rooms.ListAsync(new RoomListQuery { BuildingId = room.BuildingId, From = Today, To = Today.AddDays(5) });
        during.Items.Should().ContainSingle().Which.Should().Match<RoomDto>(r => r.IsOccupied && r.IsAvailable == false);
        var after = await rooms.ListAsync(new RoomListQuery { BuildingId = room.BuildingId, From = Today.AddDays(11), To = Today.AddDays(20) });
        after.Items.Should().ContainSingle().Which.IsAvailable.Should().BeTrue();
    }

    [DockerFact]
    public async Task BR16_expired_is_computed_and_filterable_and_roomId_filters()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db);
        var otherRoom = await ContractData.RoomAsync(db);
        var resident = await ContractData.ResidentAsync(db);
        var service = Contracts(db);
        var expired = await service.CreateAsync(new(resident.Id, room.Id, Today.AddMonths(-3), Today.AddDays(-1)));
        var endsToday = await service.CreateAsync(new(resident.Id, room.Id, Today, Today.AddMonths(1)));
        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, otherRoom.Id, Today, Today.AddMonths(1)));

        expired.DisplayStatus.Should().Be("Expired");
        expired.Status.Should().Be("Active");

        async Task<IEnumerable<int>> Ids(string? status) =>
            (await service.ListAsync(new ContractListQuery { RoomId = room.Id, Status = status }, Admin)).Items.Select(c => c.Id);

        (await Ids(null)).Should().Equal(endsToday.Id, expired.Id);
        (await Ids("expired")).Should().Equal(expired.Id);
        (await Ids("Active")).Should().Equal(endsToday.Id);
        (await Ids("Terminated")).Should().BeEmpty();
        await ((Func<Task>)(() => Ids("Pending"))).Should().ThrowAsync<ValidationException>();
    }

    [DockerFact]
    public async Task BR12_database_rejects_a_second_contract_of_the_same_resident_even_without_the_service()
    {
        await using var db = await DbAsync();
        var (_, existing) = await FullRoomAsync(db);
        var other = await ContractData.RoomAsync(db);
        db.Add(new Contract
        {
            RoomId = other.Id, ResidentId = existing.ResidentId,
            StartDate = D("2026-11-30"), EndDate = D("2026-12-31"), MonthlyRent = 1,
        });

        var error = await ((Func<Task>)(() => db.SaveChangesAsync())).Should().ThrowAsync<DbUpdateException>();
        error.Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(ContractService.ResidentPeriodConstraint);
    }

    [DockerFact]
    public async Task BR02_capacity_cannot_drop_below_the_peak_of_overlapping_contracts_from_today()
    {
        await using var db = await DbAsync();
        var room = await ContractData.RoomAsync(db, capacity: 4);
        var service = Contracts(db);
        // Tuong lai: hai nguoi cung luc o dau thang sau; hop dong da ket thuc khong tinh.
        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, Today.AddMonths(-3), Today.AddDays(-1)));
        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, Today, Today.AddMonths(2)));
        await service.CreateAsync(new((await ContractData.ResidentAsync(db)).Id, room.Id, Today.AddMonths(1), Today.AddMonths(3)));

        var rooms = new RoomService(db, new HousingTestClock(), new RoomListQueryValidator(),
            new CreateRoomRequestValidator(), new UpdateRoomRequestValidator());
        UpdateRoomRequest Request(int capacity) => new(room.RoomNumber, room.Floor, capacity, room.MonthlyRentPerPerson, true);

        (await ((Func<Task>)(() => rooms.UpdateAsync(room.Id, Request(1)))).Should().ThrowAsync<HousingException>())
            .Which.RuleCode.Should().Be("BR-02");
        (await rooms.UpdateAsync(room.Id, Request(2))).Capacity.Should().Be(2);
    }
}

/// <summary>Contracts qua HTTP that: status code, phan quyen, audit va tranh chap dong thoi (BR-14).</summary>
public class ContractApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private const int Rounds = 20;
    private static readonly string DemoPassword = "Aa1!" + Guid.NewGuid().ToString("N");
    private static readonly string JwtKey = TestHost.RandomJwtKey();
    // Tuong doi theo hom nay: API chay dong ho that, ngay co dinh se het han va lam BR-05 sai.
    private static readonly DateOnly Start = HousingTime.Today(TimeProvider.System).AddMonths(2), End = Start.AddMonths(6);

    private WebApplicationFactory<Program> CreateFactory() =>
        TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = pg.ConnectionString,
            ["Jwt:Key"] = JwtKey,
            ["Seed:Enabled"] = "true",
            ["Seed:DemoPassword"] = DemoPassword,
            ["Database:MigrateOnStartup"] = "true",
        });

    private static async Task<HttpClient> ClientAsAsync(WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token);
        return client;
    }

    private static Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory) => ClientAsAsync(factory, "admin@dorm.test");

    private static Task<HttpResponseMessage> PostContract(HttpClient client, int residentId, int roomId) =>
        client.PostAsJsonAsync("/api/contracts", new CreateContractRequest(residentId, roomId, Start, End));

    private static async Task<string?> RuleCodeAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ruleCode").GetString();
    }

    [DockerFact]
    public async Task Create_get_terminate_return_the_documented_status_codes_and_are_audited()
    {
        await using var factory = CreateFactory();
        var admin = await AdminAsync(factory);
        await using var db = pg.NewContext();
        var room = await ContractData.RoomAsync(db, capacity: 1);
        var resident = await ContractData.ResidentAsync(db);

        var created = await PostContract(admin, resident.Id, room.Id);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = (await created.Content.ReadFromJsonAsync<ContractDto>())!;
        created.Headers.Location!.ToString().Should().Be($"/api/contracts/{dto.Id}");

        (await RuleCodeAsync(await PostContract(admin, resident.Id, room.Id))).Should().Be("BR-11");
        (await PostContract(admin, 0, room.Id)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await PostContract(admin, resident.Id, int.MaxValue)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.GetAsync($"/api/contracts/{dto.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await admin.GetAsync("/api/contracts/2147483647")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await admin.GetAsync("/api/contracts?status=x")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var terminate = $"/api/contracts/{dto.Id}/terminate";
        (await admin.PostAsJsonAsync(terminate, new { terminatedAt = Start.AddDays(1) })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await admin.PostAsJsonAsync(terminate, new TerminateContractRequest(Start.AddDays(1), "ly do"))).StatusCode
            .Should().Be(HttpStatusCode.OK);
        (await RuleCodeAsync(await admin.PostAsJsonAsync(terminate, new TerminateContractRequest(Start, "lan hai"))))
            .Should().Be("BR-15");

        var actions = await db.AuditLogs.Where(a => a.EntityName == nameof(Contract) && a.EntityId == dto.Id.ToString())
            .OrderBy(a => a.Id).Select(a => a.Action).ToListAsync();
        actions.Should().Equal("CreateContract", "TerminateContract");
    }

    [DockerFact]
    public async Task Resident_sees_only_own_contracts_and_only_admin_can_write()
    {
        await using var factory = CreateFactory();
        var admin = await AdminAsync(factory);
        await using var db = pg.NewContext();
        var room = await ContractData.RoomAsync(db, capacity: 2);

        var code = ContractData.NewCode();
        var email = $"{code.ToLowerInvariant()}@dorm.test";
        var register = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(code, "Sinh vien gia", new(2005, 1, 1), "0900000000", email, DemoPassword));
        var mineId = (await register.Content.ReadFromJsonAsync<ResidentDto>())!.Id;
        (await admin.PostAsJsonAsync($"/api/residents/{mineId}/approve", new ApproveResidentRequest(null))).EnsureSuccessStatusCode();
        var other = await ContractData.ResidentAsync(db);

        var mine = (await (await PostContract(admin, mineId, room.Id)).Content.ReadFromJsonAsync<ContractDto>())!;
        var theirs = (await (await PostContract(admin, other.Id, room.Id)).Content.ReadFromJsonAsync<ContractDto>())!;

        var client = await ClientAsAsync(factory, email);
        var page = await client.GetFromJsonAsync<PagedResult<ContractDto>>($"/api/contracts?roomId={room.Id}");
        page!.Items.Select(c => c.Id).Should().Equal(mine.Id);
        (await client.GetFromJsonAsync<PagedResult<ContractDto>>($"/api/contracts?residentId={other.Id}"))!.Items.Should().BeEmpty();
        (await client.GetAsync($"/api/contracts/{mine.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/contracts/{theirs.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await PostContract(client, mineId, room.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PostAsJsonAsync($"/api/contracts/{mine.Id}/terminate", new TerminateContractRequest(Start, "x")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var staff = await ClientAsAsync(factory, "staff@dorm.test");
        (await staff.GetAsync("/api/contracts")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await PostContract(staff, mineId, room.Id)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await factory.CreateClient().GetAsync("/api/contracts")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task BR16_contract_dates_cannot_be_edited_only_terminated()
    {
        await using var factory = CreateFactory();
        var admin = await AdminAsync(factory);
        await using var db = pg.NewContext();
        var room = await ContractData.RoomAsync(db, capacity: 1);
        var resident = await ContractData.ResidentAsync(db);
        var dto = (await (await PostContract(admin, resident.Id, room.Id)).Content.ReadFromJsonAsync<ContractDto>())!;

        // Khong co endpoint sua hop dong (D-06), nen khong doi duoc ngay cua hop dong da lap hoa don.
        var body = new CreateContractRequest(resident.Id, room.Id, Start, End.AddDays(1));
        (await admin.PutAsJsonAsync($"/api/contracts/{dto.Id}", body)).StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await admin.PatchAsJsonAsync($"/api/contracts/{dto.Id}", body)).StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await admin.GetFromJsonAsync<ContractDto>($"/api/contracts/{dto.Id}"))!.EndDate.Should().Be(End);
    }

    [DockerTheory]
    [InlineData(true, "BR-11")]   // hai cu dan, phong chi con mot cho
    [InlineData(false, "BR-12")]  // mot cu dan, hai phong
    public async Task BR14_concurrent_creates_give_exactly_one_201_and_one_409(bool sameRoom, string ruleCode)
    {
        await using var factory = CreateFactory();
        var admin = await AdminAsync(factory);
        await using var db = pg.NewContext();

        for (var round = 0; round < Rounds; round++)
        {
            var room = await ContractData.RoomAsync(db, capacity: 1);
            var otherRoom = sameRoom ? room : await ContractData.RoomAsync(db, capacity: 1);
            var first = await ContractData.ResidentAsync(db);
            var second = sameRoom ? await ContractData.ResidentAsync(db) : first;

            var responses = await Task.WhenAll(
                PostContract(admin, first.Id, room.Id),
                PostContract(admin, second.Id, otherRoom.Id));

            responses.Select(r => r.StatusCode).Should()
                .BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict], $"round {round}");
            (await RuleCodeAsync(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).Should().Be(ruleCode);
        }
    }

    [DockerTheory]
    [InlineData("rooms")]
    [InlineData("buildings")]
    public async Task BR05_contract_and_deactivation_cannot_both_succeed(string resource)
    {
        await using var factory = CreateFactory();
        var admin = await AdminAsync(factory);
        await using var db = pg.NewContext();

        for (var round = 0; round < Rounds; round++)
        {
            var room = await ContractData.RoomAsync(db);
            var resident = await ContractData.ResidentAsync(db);
            var id = resource == "rooms" ? room.Id : room.BuildingId;

            var create = PostContract(admin, resident.Id, room.Id);
            var deactivate = admin.DeleteAsync($"/api/{resource}/{id}");
            await Task.WhenAll(create, deactivate);

            (create.Result.IsSuccessStatusCode && deactivate.Result.IsSuccessStatusCode).Should().BeFalse($"round {round}");
        }
    }
}

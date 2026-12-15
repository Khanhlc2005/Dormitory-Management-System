using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dorm.Application.Common;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Tests.Service;

public class RepairAndAuditApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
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

    private static async Task<(HttpClient Client, LoginResponse Login)> LoginAsAsync(
        WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        res.StatusCode.Should().Be(HttpStatusCode.OK, $"login as {email} should succeed");
        var login = (await res.Content.ReadFromJsonAsync<LoginResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return (client, login);
    }

    private static async Task<int> EnsureTestHousingAndServiceSeedAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var today = Dorm.Application.Common.VietnamTime.Today(clock);

        var residentUser = await db.Users.FirstAsync(u => u.Email == "resident@dorm.test");
        var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == residentUser.Id);
        if (resident is null)
        {
            resident = new Resident
            {
                UserId = residentUser.Id,
                StudentCode = "SVT001",
                FullName = residentUser.FullName,
                DateOfBirth = new DateOnly(2005, 1, 1),
                Phone = "0901234567",
                Email = residentUser.Email!,
                Status = ResidentStatus.Approved,
            };
            db.Residents.Add(resident);
            await db.SaveChangesAsync();
        }

        var activeRoomId = await db.Contracts
            .AsNoTracking()
            .Where(c => c.ResidentId == resident.Id
                        && c.Status == ContractStatus.Active
                        && c.StartDate <= today
                        && c.EndDate >= today)
            .Select(c => (int?)c.Bed.RoomId)
            .FirstOrDefaultAsync();

        if (activeRoomId is null)
        {
            var bed = await db.Beds
                .Include(b => b.Room)
                .FirstOrDefaultAsync(b => b.Status == BedStatus.Available && b.Room.IsActive);

            if (bed is null)
            {
                var bld = new Building { Code = "T1", Name = "Test Hall", Address = "Test St", IsActive = true };
                db.Buildings.Add(bld);
                await db.SaveChangesAsync();

                var room = new Room { BuildingId = bld.Id, RoomNumber = "T101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000m, IsActive = true };
                db.Rooms.Add(room);
                await db.SaveChangesAsync();

                bed = new Bed { RoomId = room.Id, BedCode = "T101-1", Status = BedStatus.Available, Room = room };
                db.Beds.Add(bed);
                await db.SaveChangesAsync();
            }

            db.Contracts.Add(new Contract
            {
                ResidentId = resident.Id,
                BedId = bed.Id,
                StartDate = today.AddMonths(-1),
                EndDate = today.AddMonths(3),
                MonthlyRent = bed.Room.MonthlyRentPerBed,
                Status = ContractStatus.Active,
            });
            await db.SaveChangesAsync();
            activeRoomId = bed.RoomId;
        }

        await ServiceSeed.SeedAsync(scope.ServiceProvider);
        return activeRoomId.Value;
    }

    [DockerFact]
    public async Task ServiceSeed_creates_all_six_statuses_and_is_idempotent()
    {
        await using var factory = CreateFactory();
        await EnsureTestHousingAndServiceSeedAsync(factory);
        var (adminClient, _) = await LoginAsAsync(factory, "admin@dorm.test");

        var list = await adminClient.GetFromJsonAsync<PagedResult<RepairListItemDto>>("/api/repairs?pageSize=50");
        list.Should().NotBeNull();
        list!.Items.Select(x => x.Status).Distinct().Should().Contain(
            ["Submitted", "Assigned", "InProgress", "Completed", "Rejected", "Cancelled"]);

        var countBefore = list.TotalCount;

        // Chay lai ServiceSeed lan 2 -> idempotent, khong nhan doi ban ghi.
        using (var scope = factory.Services.CreateScope())
        {
            await ServiceSeed.SeedAsync(scope.ServiceProvider);
        }

        var listAfter = await adminClient.GetFromJsonAsync<PagedResult<RepairListItemDto>>("/api/repairs?pageSize=50");
        listAfter!.TotalCount.Should().Be(countBefore);
    }

    [DockerFact]
    public async Task Authorization_401_and_403_for_repairs_and_audit_logs()
    {
        await using var factory = CreateFactory();
        var anon = factory.CreateClient();

        (await anon.GetAsync("/api/repairs")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anon.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var (financeClient, _) = await LoginAsAsync(factory, "finance@dorm.test");
        (await financeClient.GetAsync("/api/repairs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await financeClient.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var (residentClient, _) = await LoginAsAsync(factory, "resident@dorm.test");
        (await residentClient.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var (staffClient, _) = await LoginAsAsync(factory, "staff@dorm.test");
        (await staffClient.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var (adminClient, _) = await LoginAsAsync(factory, "admin@dorm.test");
        (await adminClient.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.OK);

        var (managerClient, _) = await LoginAsAsync(factory, "manager@dorm.test");
        (await managerClient.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [DockerFact]
    public async Task Repair_BR36_create_validation_and_room_contract_scope()
    {
        await using var factory = CreateFactory();
        var residentRoomId = await EnsureTestHousingAndServiceSeedAsync(factory);
        var (residentClient, _) = await LoginAsAsync(factory, "resident@dorm.test");
        var (adminClient, _) = await LoginAsAsync(factory, "admin@dorm.test");

        int otherRoomId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var buildingId = await db.Buildings.Select(b => b.Id).FirstAsync();

            var otherRoom = new Room
            {
                BuildingId = buildingId,
                RoomNumber = "Z" + Random.Shared.Next(100, 999),
                Floor = 2,
                Capacity = 4,
                MonthlyRentPerBed = 1_200_000m,
                IsActive = true,
            };
            db.Rooms.Add(otherRoom);
            await db.SaveChangesAsync();
            otherRoomId = otherRoom.Id;
        }

        // Validation 400: title rong / > 100 ky tu
        var badTitleRes = await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(residentRoomId, "", "desc"));
        badTitleRes.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var tooLongTitle = await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(residentRoomId, new string('A', 101), "desc"));
        tooLongTitle.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // BR-36: Resident tao don cho phong KHONG co hop dong Active -> 403
        var forbiddenRoomRes = await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(otherRoomId, "Đèn hỏng", "Chi tiết"));
        forbiddenRoomRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // BR-36: Resident tao don cho phong cua minh -> 201 Created + StatusHistory
        var okRes = await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(residentRoomId, "Hỏng công tắc đèn", "Công tắc không bật được."));
        okRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await okRes.Content.ReadFromJsonAsync<RepairDetailDto>())!;
        created.Status.Should().Be("Submitted");
        created.RequestNo.Should().StartWith("REQ-");
        created.StatusHistory.Should().HaveCount(1);
        created.StatusHistory[0].ToStatus.Should().Be("Submitted");

        // Admin tao don cho phong Active bat ky -> 201 Created
        var adminOk = await adminClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(otherRoomId, "Kiểm tra điều hòa", "Bảo trì định kỳ"));
        adminOk.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // D-90: hop dong Terminated van giu giuong den het EndDate (= TerminatedAt, BR-15).
    [DockerTheory]
    [InlineData(0, true)]
    [InlineData(10, true)]
    [InlineData(-1, false)]
    public async Task Repair_BR36_terminated_contract_counts_until_EndDate(int endOffsetDays, bool stillHoldsBed)
    {
        await using var factory = CreateFactory();
        await EnsureTestHousingAndServiceSeedAsync(factory);

        var tag = Guid.NewGuid().ToString("N")[..8];
        var email = $"term-{tag}@dorm.test";
        int roomId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var today = VietnamTime.Today(scope.ServiceProvider.GetRequiredService<TimeProvider>());

            var user = new AppUser { UserName = email, Email = email, FullName = "Terminated Resident", IsActive = true };
            (await users.CreateAsync(user, DemoPassword)).Succeeded.Should().BeTrue();
            (await users.AddToRoleAsync(user, Roles.Resident)).Succeeded.Should().BeTrue();

            var building = new Building { Code = "D" + tag, Name = "D-90 Hall", Address = "Test St", IsActive = true };
            var room = new Room { Building = building, RoomNumber = "D101", Floor = 1, Capacity = 4, MonthlyRentPerBed = 1_200_000m, IsActive = true };
            var bed = new Bed { Room = room, BedCode = "D101-1", Status = BedStatus.Available };
            var resident = new Resident
            {
                UserId = user.Id,
                StudentCode = "SV" + tag,
                FullName = user.FullName,
                DateOfBirth = new DateOnly(2005, 1, 1),
                Phone = "0901234567",
                Email = email,
                Status = ResidentStatus.Approved,
            };
            db.Contracts.Add(new Contract
            {
                Resident = resident,
                Bed = bed,
                StartDate = today.AddMonths(-1),
                EndDate = today.AddDays(endOffsetDays),
                MonthlyRent = 1_200_000m,
                Status = ContractStatus.Terminated,
                TerminatedAt = today.AddDays(endOffsetDays),
                TerminationReason = "Test",
            });
            await db.SaveChangesAsync();
            roomId = room.Id;
        }

        var (client, _) = await LoginAsAsync(factory, email);

        var rooms = await client.GetFromJsonAsync<List<RepairRoomOptionDto>>("/api/repairs/available-rooms");
        var create = await client.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(roomId, "Broken light", "Details"));

        if (stillHoldsBed)
        {
            rooms!.Select(r => r.Id).Should().Equal(roomId);
            create.StatusCode.Should().Be(HttpStatusCode.Created);
        }
        else
        {
            rooms.Should().BeEmpty();
            create.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [DockerFact]
    public async Task Repair_BR37_BR38_BR39_state_machine_and_audit_log()
    {
        await using var factory = CreateFactory();
        var roomId = await EnsureTestHousingAndServiceSeedAsync(factory);
        var (adminClient, _) = await LoginAsAsync(factory, "admin@dorm.test");
        var (staffClient, staffLogin) = await LoginAsAsync(factory, "staff@dorm.test");
        var (residentClient, _) = await LoginAsAsync(factory, "resident@dorm.test");
        var (_, financeLogin) = await LoginAsAsync(factory, "finance@dorm.test");

        // 1. Resident tao don
        var createRes = await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(roomId, "Sửa quạt hút mùi", "Quạt không quay."));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var req = (await createRes.Content.ReadFromJsonAsync<RepairDetailDto>())!;

        // 2. BR-38: Admin giao cho user khong phai MaintenanceStaff -> 409
        var badAssign = await adminClient.PostAsJsonAsync($"/api/repairs/{req.Id}/assign", new AssignRepairRequest(financeLogin.User.Id, "Sai role"));
        badAssign.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var badAssignJson = await badAssign.Content.ReadFromJsonAsync<JsonElement>();
        badAssignJson.GetProperty("ruleCode").GetString().Should().Be("BR-38");

        // 3. Admin giao cho MaintenanceStaff -> 200 Assigned
        var assignRes = await adminClient.PostAsJsonAsync($"/api/repairs/{req.Id}/assign", new AssignRepairRequest(staffLogin.User.Id, "Xử lý sớm"));
        assignRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var assigned = (await assignRes.Content.ReadFromJsonAsync<RepairDetailDto>())!;
        assigned.Status.Should().Be("Assigned");
        assigned.CurrentAssignment.Should().NotBeNull();
        assigned.CurrentAssignment!.StaffId.Should().Be(staffLogin.User.Id);

        // 4. BR-37: Chuyen thang Assigned -> Completed (bo qua Start) -> 409
        var skipStart = await staffClient.PatchAsJsonAsync($"/api/repairs/{req.Id}/status", new ChangeRepairStatusRequest("Complete", ResolutionNote: "Done"));
        skipStart.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await skipStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ruleCode").GetString().Should().Be("BR-37");

        // 5. BR-37: Resident huy don da Assigned -> 409
        var cancelAssigned = await residentClient.PatchAsJsonAsync($"/api/repairs/{req.Id}/status", new ChangeRepairStatusRequest("Cancel"));
        cancelAssigned.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 6. Staff Start -> 200 InProgress
        var startRes = await staffClient.PatchAsJsonAsync($"/api/repairs/{req.Id}/status", new ChangeRepairStatusRequest("Start", Note: "Đang kiểm tra"));
        startRes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await startRes.Content.ReadFromJsonAsync<RepairDetailDto>())!.Status.Should().Be("InProgress");

        // 7. BR-37: Staff Complete thieu ResolutionNote -> 400
        var completeNoNote = await staffClient.PatchAsJsonAsync($"/api/repairs/{req.Id}/status", new ChangeRepairStatusRequest("Complete"));
        completeNoNote.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 8. Staff Complete co ResolutionNote -> 200 Completed + CompletedAt + 4 status history entries
        var completeRes = await staffClient.PatchAsJsonAsync($"/api/repairs/{req.Id}/status", new ChangeRepairStatusRequest("Complete", ResolutionNote: "Đã thay tụ điện quạt."));
        completeRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var completed = (await completeRes.Content.ReadFromJsonAsync<RepairDetailDto>())!;
        completed.Status.Should().Be("Completed");
        completed.CompletedAt.Should().NotBeNull();
        completed.ResolutionNote.Should().Be("Đã thay tụ điện quạt.");
        completed.StatusHistory.Should().HaveCount(4);

        // 9. BR-37: Khong the Assign lai don da Completed -> 409
        var reassignDone = await adminClient.PostAsJsonAsync($"/api/repairs/{req.Id}/assign", new AssignRepairRequest(staffLogin.User.Id, "Thử lại"));
        reassignDone.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 10. Reject (bat buoc ly do) & Cancel (Resident chu don o Submitted)
        var req2 = (await (await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(roomId, "Đơn test reject", "Mô tả")))
            .Content.ReadFromJsonAsync<RepairDetailDto>())!;
        (await adminClient.PatchAsJsonAsync($"/api/repairs/{req2.Id}/status", new ChangeRepairStatusRequest("Reject")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await adminClient.PatchAsJsonAsync($"/api/repairs/{req2.Id}/status", new ChangeRepairStatusRequest("Reject", Note: "Không hợp lệ")))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var req3 = (await (await residentClient.PostAsJsonAsync("/api/repairs", new CreateRepairRequest(roomId, "Đơn test cancel", "Mô tả")))
            .Content.ReadFromJsonAsync<RepairDetailDto>())!;
        (await residentClient.PatchAsJsonAsync($"/api/repairs/{req3.Id}/status", new ChangeRepairStatusRequest("Cancel")))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // 11. AuditLog ghi nhan AssignRequest va ChangeRequestStatus cho MaintenanceRequest
        var auditRes = await adminClient.GetFromJsonAsync<PagedResult<AuditLogDto>>(
            $"/api/audit-logs?entityName=MaintenanceRequest&entityId={req.Id}");
        auditRes.Should().NotBeNull();
        auditRes!.Items.Should().Contain(a => a.Action == "AssignRequest" && a.EntityId == req.Id.ToString());
        auditRes.Items.Should().Contain(a => a.Action == "ChangeRequestStatus" && a.EntityId == req.Id.ToString());
    }
}

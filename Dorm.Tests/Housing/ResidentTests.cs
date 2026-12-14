using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Dorm.Application.Common;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Access.Services;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dorm.Tests.Housing;

/// <summary>BR-10 phan du lieu dau vao va ham BR-09: khong can DB.</summary>
public class ResidentValidatorTests
{
    private static readonly RegisterRequestValidator Validator = new(new HousingTestClock());

    private static RegisterRequest Valid() =>
        new("SV1", "Sinh vien gia", new(2005, 1, 1), "0900000000", "a@dorm.test", "Aa1!aaaa");

    [Theory]
    [InlineData(0, true)]   // dung sinh nhat 16 tuoi
    [InlineData(1, false)]  // con 1 ngay nua moi du 16
    [InlineData(-1, true)]
    public void BR10_age_boundary_uses_today_in_vietnam(int daysAfterBoundary, bool valid)
    {
        var birth = HousingTestClock.Today.AddYears(-16).AddDays(daysAfterBoundary);
        Validator.Validate(Valid() with { DateOfBirth = birth }).IsValid.Should().Be(valid);
    }

    [Theory]
    [InlineData("090000000")]
    [InlineData("09000000000")]
    [InlineData("1900000000")]
    [InlineData("09000 0000")]
    [InlineData("0900000000\n")]
    public void BR10_rejects_bad_phone(string phone) =>
        Validator.Validate(Valid() with { Phone = phone }).IsValid.Should().BeFalse();

    [Theory]
    [InlineData("a")]
    [InlineData("a@b")]
    [InlineData("a b@dorm.test")]
    public void BR10_rejects_bad_email(string email) =>
        Validator.Validate(Valid() with { Email = email }).IsValid.Should().BeFalse();

    [Theory]
    [InlineData(ResidentStatus.Pending)]
    [InlineData(ResidentStatus.Rejected)]
    [InlineData(ResidentStatus.Inactive)]
    public void BR09_only_approved_resident_can_have_contract(ResidentStatus status)
    {
        var act = () => ResidentRules.EnsureCanHaveContract(status);
        act.Should().Throw<BusinessRuleException>().Which.RuleCode.Should().Be("BR-09");
    }
}

/// <summary>BR-07 den BR-10 qua HTTP that tren PostgreSQL (Testcontainers). Moi test tu dang ky tai khoan rieng.</summary>
public class ResidentApiTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly string DemoPassword = "Aa1!" + Guid.NewGuid().ToString("N");

    private WebApplicationFactory<Program> CreateFactory() =>
        TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = pg.ConnectionString,
            ["Jwt:Key"] = JwtKey,
            ["Seed:Enabled"] = "true",
            ["Seed:DemoPassword"] = DemoPassword,
            ["Database:MigrateOnStartup"] = "true",
        });

    private static readonly string JwtKey = TestHost.RandomJwtKey();

    private static async Task<HttpClient> ClientAsAsync(WebApplicationFactory<Program> factory, string email)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new("Bearer", (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token);
        return client;
    }

    private static RegisterRequest NewRegistration()
    {
        var code = "SV" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        return new RegisterRequest(code, "Sinh vien gia", new(2005, 1, 1), "0900000000",
            $"{code.ToLowerInvariant()}@dorm.test", DemoPassword);
    }

    private static async Task<ResidentDto> RegisterAsync(WebApplicationFactory<Program> factory, RegisterRequest request)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register", request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = (await response.Content.ReadFromJsonAsync<ResidentDto>())!;
        response.Headers.Location!.ToString().Should().Be($"/api/residents/{dto.Id}");
        return dto;
    }

    private static UpdateResidentRequest Edit(ResidentDto r, string? status = null) =>
        new(r.FullName, r.DateOfBirth, r.Phone, r.Email, status);

    private static Contract NewContract(int residentId, DateOnly start, DateOnly end)
    {
        var room = new Room
        {
            Building = new Building { Code = "R" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), Name = "Toa test" },
            RoomNumber = "R101", Floor = 1, Capacity = 2, MonthlyRentPerBed = 1_000_000,
        };
        return new Contract
        {
            ResidentId = residentId, Bed = new Bed { Room = room, BedCode = "R101-1" },
            StartDate = start, EndDate = end, MonthlyRent = 1_000_000,
        };
    }

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.Should().Be(status);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string?> RuleCodeAsync(HttpResponseMessage response) =>
        (await ProblemAsync(response, HttpStatusCode.Conflict)).GetProperty("ruleCode").GetString();

    [DockerFact]
    public async Task BR07_register_creates_pending_resident_who_can_login_and_see_only_own_profile()
    {
        await using var factory = CreateFactory();
        var mine = await RegisterAsync(factory, NewRegistration());
        var other = await RegisterAsync(factory, NewRegistration());
        mine.Status.Should().Be("Pending");

        var client = await ClientAsAsync(factory, mine.Email);
        var page = await client.GetFromJsonAsync<PagedResult<ResidentDto>>("/api/residents");
        page!.Items.Select(r => r.Id).Should().Equal(mine.Id);
        (await client.GetAsync($"/api/residents/{mine.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/residents/{other.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PutAsJsonAsync($"/api/residents/{other.Id}", Edit(other))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PutAsJsonAsync($"/api/residents/{mine.Id}", Edit(mine))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/buildings")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [DockerFact]
    public async Task BR10_duplicate_student_code_or_email_returns_409_on_that_field()
    {
        await using var factory = CreateFactory();
        var first = NewRegistration();
        await RegisterAsync(factory, first);
        var client = factory.CreateClient();

        var sameEmail = await client.PostAsJsonAsync("/api/auth/register",
            NewRegistration() with { Email = first.Email.ToUpperInvariant() });
        var emailProblem = await ProblemAsync(sameEmail, HttpStatusCode.Conflict);
        emailProblem.GetProperty("ruleCode").GetString().Should().Be("BR-10");
        emailProblem.GetProperty("errors").TryGetProperty("Email", out _).Should().BeTrue();

        var sameCode = await client.PostAsJsonAsync("/api/auth/register",
            NewRegistration() with { StudentCode = first.StudentCode.ToLowerInvariant() });
        (await ProblemAsync(sameCode, HttpStatusCode.Conflict)).GetProperty("errors")
            .TryGetProperty("StudentCode", out _).Should().BeTrue();

        var badPhone = await client.PostAsJsonAsync("/api/auth/register", NewRegistration() with { Phone = "123" });
        (await ProblemAsync(badPhone, HttpStatusCode.BadRequest)).GetProperty("errors")
            .TryGetProperty("Phone", out _).Should().BeTrue();
    }

    [DockerFact]
    public async Task BR08_approve_and_reject_only_from_pending_and_are_audited()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var toApprove = await RegisterAsync(factory, NewRegistration());
        var toReject = await RegisterAsync(factory, NewRegistration());

        var approved = await (await admin.PostAsync($"/api/residents/{toApprove.Id}/approve", null))
            .Content.ReadFromJsonAsync<ResidentDto>();
        approved!.Status.Should().Be("Approved");
        approved.ReviewedBy.Should().NotBeNull();
        approved.ReviewedAt.Should().NotBeNull();

        (await admin.PostAsJsonAsync($"/api/residents/{toReject.Id}/reject", new RejectResidentRequest("  ")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var rejected = await (await admin.PostAsJsonAsync($"/api/residents/{toReject.Id}/reject", new RejectResidentRequest("Thieu giay to")))
            .Content.ReadFromJsonAsync<ResidentDto>();
        (rejected!.Status, rejected.ReviewNote).Should().Be(("Rejected", "Thieu giay to"));

        (await RuleCodeAsync(await admin.PostAsync($"/api/residents/{toApprove.Id}/approve", null))).Should().Be("BR-08");
        (await RuleCodeAsync(await admin.PostAsync($"/api/residents/{toReject.Id}/approve", null))).Should().Be("BR-08");
        (await RuleCodeAsync(await admin.PostAsJsonAsync($"/api/residents/{toApprove.Id}/reject", new RejectResidentRequest("x"))))
            .Should().Be("BR-08");
        (await RuleCodeAsync(await admin.PutAsJsonAsync($"/api/residents/{toReject.Id}", Edit(rejected, "Approved"))))
            .Should().Be("BR-09");
        (await admin.PostAsync("/api/residents/999999/approve", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        await using var db = pg.NewContext();
        var ids = new[] { toApprove.Id.ToString(), toReject.Id.ToString() };
        var actions = await db.AuditLogs.Where(a => a.EntityName == nameof(Resident) && ids.Contains(a.EntityId))
            .Select(a => a.Action).ToListAsync();
        actions.Should().Contain("ApproveResident").And.Contain("RejectResident");
    }

    [DockerFact]
    public async Task Only_admin_reviews_and_resident_cannot_change_own_status()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var pending = await RegisterAsync(factory, NewRegistration());

        foreach (var email in new[] { "staff@dorm.test", "finance@dorm.test", "manager@dorm.test", "resident@dorm.test" })
            (await (await ClientAsAsync(factory, email)).PostAsync($"/api/residents/{pending.Id}/approve", null))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden, email);
        (await (await ClientAsAsync(factory, "staff@dorm.test")).GetAsync("/api/residents"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await admin.PostAsync($"/api/residents/{pending.Id}/approve", null);
        var client = await ClientAsAsync(factory, pending.Email);
        (await client.PutAsJsonAsync($"/api/residents/{pending.Id}", Edit(pending, "Inactive")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.PutAsJsonAsync($"/api/residents/{pending.Id}", Edit(pending) with { Phone = "0911111111" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [DockerFact]
    public async Task BR10_admin_email_change_moves_login_and_rejects_taken_email()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var resident = await RegisterAsync(factory, NewRegistration());

        var taken = await admin.PutAsJsonAsync($"/api/residents/{resident.Id}", Edit(resident) with { Email = "Staff@dorm.test" });
        (await RuleCodeAsync(taken)).Should().Be("BR-10");

        var newEmail = "moi-" + resident.Email;
        var updated = await admin.PutAsJsonAsync($"/api/residents/{resident.Id}", Edit(resident) with { Email = newEmail });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        await ClientAsAsync(factory, newEmail);
    }

    [DockerFact]
    public async Task BR09_inactive_is_blocked_while_a_contract_has_not_ended()
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var resident = await RegisterAsync(factory, NewRegistration());
        (await RuleCodeAsync(await admin.PutAsJsonAsync($"/api/residents/{resident.Id}", Edit(resident, "Inactive"))))
            .Should().Be("BR-09"); // Pending sang Inactive
        await admin.PostAsync($"/api/residents/{resident.Id}/approve", null);

        var today = HousingTime.Today(TimeProvider.System);
        await using var db = pg.NewContext();
        var contract = NewContract(resident.Id, today.AddMonths(-1), today);
        db.Add(contract);
        await db.SaveChangesAsync();

        (await RuleCodeAsync(await admin.PutAsJsonAsync($"/api/residents/{resident.Id}", Edit(resident, "Inactive"))))
            .Should().Be("BR-09");

        contract.EndDate = today.AddDays(-1);
        await db.SaveChangesAsync();
        var done = await admin.PutAsJsonAsync($"/api/residents/{resident.Id}", Edit(resident, "Inactive"));
        (await done.Content.ReadFromJsonAsync<ResidentDto>())!.Status.Should().Be("Inactive");
    }

    [DockerTheory]
    [InlineData(-1, false)] // da cham dut hom qua: EndDate con trong tuong lai van duoc Inactive
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task BR09_terminated_contract_blocks_inactive_only_until_TerminatedAt(int daysFromToday, bool blocked)
    {
        await using var factory = CreateFactory();
        var admin = await ClientAsAsync(factory, "admin@dorm.test");
        var resident = await RegisterAsync(factory, NewRegistration());
        await admin.PostAsync($"/api/residents/{resident.Id}/approve", null);

        var today = HousingTime.Today(TimeProvider.System);
        var contract = NewContract(resident.Id, today.AddMonths(-1), today.AddMonths(6));
        contract.Status = ContractStatus.Terminated;
        contract.TerminatedAt = today.AddDays(daysFromToday);
        contract.TerminationReason = "test";
        await using var db = pg.NewContext();
        db.Add(contract);
        await db.SaveChangesAsync();

        var response = await admin.PutAsJsonAsync($"/api/residents/{resident.Id}", Edit(resident, "Inactive"));
        if (blocked)
            (await RuleCodeAsync(response)).Should().Be("BR-09");
        else
            (await response.Content.ReadFromJsonAsync<ResidentDto>())!.Status.Should().Be("Inactive");
    }

    [DockerFact]
    public async Task Token_without_sub_gets_401_not_500()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "dorm-api", Audience = "dorm-web", // theo appsettings.json
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["role"] = Roles.Resident },
            SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey)), SecurityAlgorithms.HmacSha256),
        });
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        await ProblemAsync(await client.GetAsync("/api/residents"), HttpStatusCode.Unauthorized);
        await ProblemAsync(await client.GetAsync("/api/residents/1"), HttpStatusCode.Unauthorized);
        await ProblemAsync(await client.PutAsJsonAsync("/api/residents/1",
            new UpdateResidentRequest("Sinh vien gia", new(2005, 1, 1), "0900000000", "a@dorm.test", null)),
            HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task HousingSeed_adds_one_approved_demo_resident()
    {
        await using (var first = CreateFactory()) first.CreateClient();
        await using var factory = CreateFactory();
        factory.CreateClient();

        await using var db = pg.NewContext();
        var seeded = await db.Residents.Where(r => r.Email == HousingSeed.DemoResidentEmail).ToListAsync();
        seeded.Should().ContainSingle().Which.Status.Should().Be(ResidentStatus.Approved);
    }

    private sealed class FailOnResidentInsert : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.Entries<Resident>().Any(e => e.State == EntityState.Added)
                ? throw new InvalidOperationException("loi gia lap khi luu ho so")
                : base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    [DockerFact]
    public async Task BR07_failure_while_saving_the_profile_leaves_no_orphan_user()
    {
        await using (var factory = CreateFactory()) factory.CreateClient(); // migrate + seed role

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(pg.ConnectionString).AddInterceptors(new FailOnResidentInsert()));
        services.AddIdentityCore<AppUser>(o => o.User.RequireUniqueEmail = true)
            .AddRoles<AppRole>().AddEntityFrameworkStores<AppDbContext>();
        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = new RegistrationService(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>(),
            new RegisterRequestValidator(TimeProvider.System));
        var request = NewRegistration();

        var act = () => service.RegisterAsync(request);
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("loi gia lap*");

        await using var db = pg.NewContext();
        (await db.Users.AnyAsync(u => u.Email == request.Email)).Should().BeFalse();
    }
}

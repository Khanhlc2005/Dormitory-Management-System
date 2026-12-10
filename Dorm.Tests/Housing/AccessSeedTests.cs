using System.Text.RegularExpressions;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dorm.Tests.Housing;

/// <summary>StaffCode cua user demo phai khop XSD cua M2 (Reader/@staffCode: MS[0-9]{3} hoac AD[0-9]{3}).</summary>
public class AccessSeedTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly Regex StaffCodePattern = new("^(MS|AD)[0-9]{3}$");

    [Fact]
    public void Staff_and_admin_demo_users_have_staff_code_matching_xsd_pattern()
    {
        var readers = AccessSeed.DemoUsers
            .Where(u => u.Role is Roles.MaintenanceStaff or Roles.DormitoryAdmin)
            .ToList();

        readers.Should().NotBeEmpty();
        readers.Should().OnlyContain(u => u.StaffCode != null && StaffCodePattern.IsMatch(u.StaffCode));
    }

    [Fact]
    public void Demo_staff_codes_are_the_agreed_values_and_unique()
    {
        var codes = AccessSeed.DemoUsers.ToDictionary(u => u.Email, u => u.StaffCode);
        codes["staff@dorm.test"].Should().Be("MS001");
        codes["staff2@dorm.test"].Should().Be("MS002");
        codes["admin@dorm.test"].Should().Be("AD001");

        AccessSeed.DemoUsers.Where(u => u.StaffCode != null).Select(u => u.StaffCode)
            .Should().OnlyHaveUniqueItems();
        AccessSeed.DemoUsers.Select(u => u.Email).Should().OnlyHaveUniqueItems();
    }

    [DockerFact]
    public async Task Seed_writes_staff_codes_and_active_users_and_is_idempotent()
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = pg.ConnectionString,
            ["Jwt:Key"] = TestHost.RandomJwtKey(),
            ["Seed:Enabled"] = "true",
            ["Seed:DemoPassword"] = "Aa1!" + Guid.NewGuid().ToString("N"),
            ["Database:MigrateOnStartup"] = "true",
        };

        await using var factory = TestHost.Create(settings);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

            // Gia lap user da co tu seed cu (StaffCode trong) roi chay lai seed.
            var staff = (await users.FindByEmailAsync("staff@dorm.test"))!;
            staff.StaffCode = null;
            (await users.UpdateAsync(staff)).Succeeded.Should().BeTrue();

            await AccessSeed.SeedAsync(scope.ServiceProvider);
        }

        using var check = factory.Services.CreateScope();
        var all = await check.ServiceProvider.GetRequiredService<UserManager<AppUser>>().Users
            .Where(u => u.Email!.EndsWith("@dorm.test")).ToListAsync();

        all.Should().HaveCount(AccessSeed.DemoUsers.Count);
        all.Should().OnlyContain(u => u.IsActive);
        all.Single(u => u.Email == "staff@dorm.test").StaffCode.Should().Be("MS001");
        all.Single(u => u.Email == "staff2@dorm.test").StaffCode.Should().Be("MS002");
        all.Single(u => u.Email == "admin@dorm.test").StaffCode.Should().Be("AD001");
        all.Where(u => u.StaffCode != null).Select(u => u.StaffCode).Should().OnlyHaveUniqueItems();
    }
}

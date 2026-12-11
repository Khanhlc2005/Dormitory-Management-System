using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dorm.Infrastructure.Modules.Access;

/// <summary>
/// Seed 5 role + user demo (moi role mot tai khoan, them staff2 cho demo reassign repair cua M3).
/// Mat khau lay tu Seed:DemoPassword, khong co thi khong seed.
/// StaffCode cua Staff/Admin theo XSD cua M2: (ST|AD)[0-9]{3}.
/// </summary>
public static class AccessSeed
{
    // TODO(Phase 05): tao ho so Resident (Approved) cho resident@dorm.test (spec Phase 03 doi sang Phase 05).
    public static readonly IReadOnlyList<(string Email, string FullName, string Role, string? StaffCode)> DemoUsers =
    [
        ("admin@dorm.test", "Demo Admin", Roles.DormitoryAdmin, "AD001"),
        ("resident@dorm.test", "Demo Resident", Roles.Resident, null),
        ("staff@dorm.test", "Demo Staff", Roles.MaintenanceStaff, "ST001"),
        ("staff2@dorm.test", "Demo Staff 2", Roles.MaintenanceStaff, "ST002"),
        ("finance@dorm.test", "Demo Finance", Roles.FinanceOfficer, "FN001"),
        ("manager@dorm.test", "Demo Manager", Roles.Manager, "MG001"),
    ];

    public static async Task SeedAsync(IServiceProvider services)
    {
        var config = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("AccessSeed");

        if (!config.GetValue<bool>("Seed:Enabled")) return;

        var password = config["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:Enabled=true nhung thieu Seed:DemoPassword; bo qua seed Access.");
            return;
        }

        var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();

        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                Ensure(await roleManager.CreateAsync(new AppRole(role)), $"role {role}");

        foreach (var (email, fullName, role, staffCode) in DemoUsers)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AppUser
                {
                    UserName = email, Email = email, EmailConfirmed = true,
                    FullName = fullName, StaffCode = staffCode, IsActive = true,
                };
                Ensure(await userManager.CreateAsync(user, password), $"user {email}");
            }
            else if (user.StaffCode != staffCode)
            {
                // Chi user demo trong DemoUsers: dua StaffCode ve gia tri seed (vd MS001 cu -> ST001).
                user.StaffCode = staffCode;
                Ensure(await userManager.UpdateAsync(user), $"cap nhat StaffCode cho {email}");
            }
            if (!await userManager.IsInRoleAsync(user, role))
                Ensure(await userManager.AddToRoleAsync(user, role), $"gan role {role} cho {email}");
        }
    }

    private static void Ensure(IdentityResult result, string what)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Seed that bai ({what}): {string.Join("; ", result.Errors.Select(e => e.Code))}");
    }
}

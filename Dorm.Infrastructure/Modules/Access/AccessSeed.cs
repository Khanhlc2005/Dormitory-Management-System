using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dorm.Infrastructure.Modules.Access;

/// <summary>Seed 5 role + 5 user demo. Mat khau lay tu Seed:DemoPassword, khong co thi khong seed.</summary>
public static class AccessSeed
{
    // TODO(Phase 3): tao ho so Resident (Approved) cho resident@dorm.test khi co HousingSeed.
    private static readonly (string Email, string FullName, string Role, string? StaffCode)[] DemoUsers =
    [
        ("admin@dorm.test", "Demo Admin", Roles.DormitoryAdmin, "AD001"),
        ("resident@dorm.test", "Demo Resident", Roles.Resident, null),
        ("staff@dorm.test", "Demo Staff", Roles.MaintenanceStaff, "ST001"),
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

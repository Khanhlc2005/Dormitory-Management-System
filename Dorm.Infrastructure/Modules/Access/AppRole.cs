using Microsoft.AspNetCore.Identity;

namespace Dorm.Infrastructure.Modules.Access;

public class AppRole : IdentityRole<int>
{
    public AppRole() { }
    public AppRole(string name) : base(name) { }
}

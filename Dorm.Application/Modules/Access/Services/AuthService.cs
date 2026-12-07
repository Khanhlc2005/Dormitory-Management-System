using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Dorm.Application.Modules.Access.Services;

public interface IAuthService
{
    /// <summary>Tra null neu sai thong tin hoac user bi vo hieu hoa (controller tra 401).</summary>
    Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default);
}

public class AuthService(UserManager<AppUser> users, AppDbContext db, IOptions<JwtOptions> options) : IAuthService
{
    private readonly JwtOptions _jwt = options.Value;

    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive) return null;
        if (!await users.CheckPasswordAsync(user, request.Password)) return null;

        var role = (await users.GetRolesAsync(user)).FirstOrDefault() ?? string.Empty;
        var resident = await db.Residents.AsNoTracking()
            .Where(r => r.UserId == user.Id)
            .Select(r => new { r.Id, r.Status })
            .FirstOrDefaultAsync(ct);

        var expires = DateTime.UtcNow.AddMinutes(_jwt.ExpiryMinutes);
        var claims = new List<Claim>
        {
            // Ten claim ngan, khop NameClaimType/RoleClaimType trong Program.cs (MapInboundClaims = false).
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new("name", user.FullName),
            new("role", role),
        };
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_jwt.Issuer, _jwt.Audience, claims, expires: expires, signingCredentials: creds);

        return new LoginResponse(
            new JwtSecurityTokenHandler().WriteToken(token), expires,
            new UserInfoDto(user.Id, user.FullName, user.Email ?? string.Empty, role,
                resident?.Id, resident?.Status.ToString()));
    }
}

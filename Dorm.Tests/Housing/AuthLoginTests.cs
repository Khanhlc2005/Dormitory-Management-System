using System.Net;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;

namespace Dorm.Tests.Housing;

public class AuthLoginTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    // Mat khau chi dung trong test, sinh ngau nhien moi lan chay.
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

    [DockerTheory]
    [InlineData("admin@dorm.test", Roles.DormitoryAdmin)]
    [InlineData("resident@dorm.test", Roles.Resident)]
    [InlineData("staff@dorm.test", Roles.MaintenanceStaff)]
    [InlineData("staff2@dorm.test", Roles.MaintenanceStaff)]
    [InlineData("finance@dorm.test", Roles.FinanceOfficer)]
    [InlineData("manager@dorm.test", Roles.Manager)]
    public async Task Demo_users_can_login_and_token_carries_role(string email, string role)
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));

        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await res.Content.ReadFromJsonAsync<LoginResponse>())!;
        body.User.Role.Should().Be(role);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body.Token);
        jwt.Claims.Should().Contain(c => c.Type == "role" && c.Value == role);
    }

    [DockerFact]
    public async Task Wrong_password_returns_401_and_missing_fields_return_400()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@dorm.test", "wrong-password")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("", "")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [DockerFact]
    public async Task Role_in_token_is_enforced_by_authorize_attributes()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        async Task<HttpStatusCode> GetBuildingsAs(string email)
        {
            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, DemoPassword));
            var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/buildings");
            request.Headers.Authorization = new("Bearer", token);
            return (await client.SendAsync(request)).StatusCode;
        }

        // 501 = da qua phan quyen (route con la stub).
        (await GetBuildingsAs("admin@dorm.test")).Should().Be(HttpStatusCode.NotImplemented);
        (await GetBuildingsAs("resident@dorm.test")).Should().Be(HttpStatusCode.Forbidden);
    }

    [DockerFact]
    public async Task Protected_route_without_token_returns_401()
    {
        await using var factory = CreateFactory();
        (await factory.CreateClient().GetAsync("/api/buildings")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

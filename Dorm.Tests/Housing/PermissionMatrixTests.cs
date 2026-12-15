using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Dorm.Api.Common;
using Dorm.Application.Modules.Access.Dtos;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;

namespace Dorm.Tests.Housing;

/// <summary>Một host dùng chung cho cả ma trận để không khởi động lại app cho từng dòng.</summary>
public sealed class MatrixHost : IAsyncLifetime
{
    public static readonly string Password = "Aa1!" + Guid.NewGuid().ToString("N");
    public PostgresFixture Pg { get; } = new();
    public string JwtKey { get; } = TestHost.RandomJwtKey();
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    private readonly Dictionary<string, string> _tokens = [];

    public async Task InitializeAsync()
    {
        await Pg.InitializeAsync();
        if (Environment.GetEnvironmentVariable("CI") != "true" && !DockerFactAttribute.IsDockerUp()) return;
        Factory = TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = Pg.ConnectionString,
            ["Jwt:Key"] = JwtKey,
            ["Seed:Enabled"] = "true",
            ["Seed:DemoPassword"] = Password,
            ["Database:MigrateOnStartup"] = "true",
        });
        var client = Factory.CreateClient();
        foreach (var account in new[] { "admin", "resident", "staff", "finance", "manager" })
        {
            var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest($"{account}@dorm.test", Password));
            login.EnsureSuccessStatusCode();
            _tokens[account] = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token;
        }
    }

    public HttpClient Client(string? account)
    {
        var client = Factory.CreateClient();
        if (account is not null) client.DefaultRequestHeaders.Authorization = new("Bearer", _tokens[account]);
        return client;
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null) await Factory.DisposeAsync();
        await Pg.DisposeAsync();
    }
}

/// <summary>Ma trận 25 endpoint của M1 × (không token + 5 role), theo M1-CONTEXT và docs API.</summary>
public class PermissionMatrixTests(MatrixHost host) : IClassFixture<MatrixHost>
{
    private const string Public = "public";
    private const string Admin = "admin";
    private const string MasterData = "admin,staff,finance,manager";
    private const string PeopleData = "admin,finance,manager,resident";
    private const string AdminOrOwner = "admin,resident";

    private static readonly string?[] Callers = [null, "admin", "resident", "staff", "finance", "manager"];

    // Id 999999 không tồn tại và body rỗng: role đúng nhận 400/404, không request nào ghi dữ liệu.
    private static readonly (string Method, string Path, string Allowed)[] Endpoints =
    [
        ("POST", "/api/auth/register", Public),
        ("POST", "/api/auth/login", Public),
        ("GET", "/api/buildings", MasterData),
        ("GET", "/api/buildings/{id}", MasterData),
        ("POST", "/api/buildings", Admin),
        ("PUT", "/api/buildings/{id}", Admin),
        ("DELETE", "/api/buildings/{id}", Admin),
        ("GET", "/api/rooms", MasterData),
        ("GET", "/api/rooms/{id}", MasterData),
        ("POST", "/api/rooms", Admin),
        ("PUT", "/api/rooms/{id}", Admin),
        ("DELETE", "/api/rooms/{id}", Admin),
        ("GET", "/api/rooms/{roomId}/beds", MasterData),
        ("POST", "/api/rooms/{roomId}/beds", Admin),
        ("PUT", "/api/beds/{id}", Admin),
        ("DELETE", "/api/beds/{id}", Admin),
        ("GET", "/api/rooms/{roomId}/furniture", MasterData),
        ("POST", "/api/rooms/{roomId}/furniture", Admin),
        ("POST", "/api/furniture/{id}/status", Admin),
        ("DELETE", "/api/furniture/{id}", Admin),
        ("GET", "/api/residents", PeopleData),
        ("GET", "/api/residents/{id}", PeopleData),
        ("PUT", "/api/residents/{id}", AdminOrOwner),
        ("POST", "/api/residents/{id}/approve", Admin),
        ("POST", "/api/residents/{id}/reject", Admin),
        ("GET", "/api/contracts", PeopleData),
        ("GET", "/api/contracts/{id}", PeopleData),
        ("POST", "/api/contracts", Admin),
        ("POST", "/api/contracts/{id}/terminate", Admin),
    ];

    public static IEnumerable<object?[]> Cases() =>
        from endpoint in Endpoints
        from caller in Callers
        select new object?[] { endpoint.Method, endpoint.Path, caller, endpoint.Allowed };

    [DockerTheory]
    [MemberData(nameof(Cases))]
    public async Task Endpoint_enforces_role_matrix(string method, string path, string? caller, string allowed)
    {
        var request = new HttpRequestMessage(new HttpMethod(method),
            path.Replace("{id}", "999999").Replace("{roomId}", "999999"));
        if (method is "POST" or "PUT") request.Content = JsonContent.Create(new { });

        var status = (await host.Client(caller).SendAsync(request)).StatusCode;

        if (allowed != Public && caller is null) status.Should().Be(HttpStatusCode.Unauthorized);
        else if (allowed != Public && !allowed.Split(',').Contains(caller)) status.Should().Be(HttpStatusCode.Forbidden);
        else
        {
            status.Should().NotBe(HttpStatusCode.Unauthorized).And.NotBe(HttpStatusCode.Forbidden);
            ((int)status).Should().BeLessThan(500);
        }
    }

    [DockerFact]
    public async Task Matrix_lists_every_M1_endpoint_published_in_swagger()
    {
        using var doc = JsonDocument.Parse(await host.Client(null).GetStringAsync("/swagger/v1/swagger.json"));
        string[] m1 = ["/api/auth", "/api/buildings", "/api/rooms", "/api/beds", "/api/furniture", "/api/residents", "/api/contracts"];

        var published = doc.RootElement.GetProperty("paths").EnumerateObject()
            .Where(p => m1.Any(prefix => p.Name == prefix || p.Name.StartsWith(prefix + "/")))
            .SelectMany(p => p.Value.EnumerateObject().Select(o => $"{o.Name.ToUpperInvariant()} {p.Name}"));

        published.Should().BeEquivalentTo(Endpoints.Select(e => $"{e.Method} {e.Path}")).And.HaveCount(29);
    }

    [DockerFact]
    public async Task Expired_token_returns_401()
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(host.JwtKey)), SecurityAlgorithms.HmacSha256);
        // Issuer/audience đúng như appsettings.json, chỉ sai ở hạn dùng.
        var expired = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "dorm-api", "dorm-web",
            [new Claim("sub", "1"), new Claim("role", "DormitoryAdmin")],
            expires: DateTime.UtcNow.AddMinutes(-5), signingCredentials: credentials));
        var client = host.Client(null);
        client.DefaultRequestHeaders.Authorization = new("Bearer", expired);

        (await client.GetAsync("/api/buildings")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [DockerFact]
    public async Task Inactive_user_cannot_login()
    {
        var email = $"off{Guid.NewGuid():N}@dorm.test";
        var client = host.Client(null);
        (await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(
            "SV" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), "Sinh vien gia",
            new(2005, 1, 1), "0900000000", email, MatrixHost.Password))).StatusCode.Should().Be(HttpStatusCode.Created);

        await using var db = host.Pg.NewContext();
        await db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));

        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, MatrixHost.Password)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unexpected_error_returns_500_ProblemDetails_without_exception_details()
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        await new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance)
            .TryHandleAsync(context, new InvalidOperationException("secret-detail"), CancellationToken.None);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        context.Response.ContentType.Should().StartWith("application/problem+json");
        var body = Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
        body.Should().NotContain("secret-detail").And.NotContain("InvalidOperationException").And.NotContain("   at ");
    }
}

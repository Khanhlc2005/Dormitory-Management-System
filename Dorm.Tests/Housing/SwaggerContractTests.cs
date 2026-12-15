using System.Text.Json;
using Dorm.Tests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Dorm.Tests.Housing;

/// <summary>Khong can DB: chi doc swagger.json de dam bao du route M1 + M2 + M3.</summary>
public class SwaggerContractTests
{
    /// <summary>25 endpoint M1 va cac status o bang API (401/403 them cho moi endpoint co [Authorize]).</summary>
    private static readonly (string Operation, int[] Statuses)[] HousingOperations =
    [
        ("POST /api/auth/register", [201, 400, 409]),
        ("POST /api/auth/login", [200, 400, 401]),
        ("GET /api/buildings", [200]),
        ("GET /api/buildings/{id}", [200, 404]),
        ("POST /api/buildings", [201, 400, 409]),
        ("PUT /api/buildings/{id}", [200, 400, 404, 409]),
        ("DELETE /api/buildings/{id}", [204, 404, 409]),
        ("GET /api/rooms", [200]),
        ("GET /api/rooms/{id}", [200, 404]),
        ("POST /api/rooms", [201, 400, 409]),
        ("PUT /api/rooms/{id}", [200, 400, 404, 409]),
        ("DELETE /api/rooms/{id}", [204, 404, 409]),
        ("GET /api/rooms/{roomId}/beds", [200, 404]),
        ("POST /api/rooms/{roomId}/beds", [201, 400, 404, 409]),
        ("PUT /api/beds/{id}", [200, 400, 404, 409]),
        ("DELETE /api/beds/{id}", [204, 404, 409]),
        ("GET /api/rooms/{roomId}/furniture", [200, 404]),
        ("POST /api/rooms/{roomId}/furniture", [201, 400, 404, 409]),
        ("POST /api/furniture/{id}/status", [200, 400, 404, 409]),
        ("DELETE /api/furniture/{id}", [204, 404]),
        ("GET /api/residents", [200]),
        ("GET /api/residents/{id}", [200, 403, 404]),
        ("PUT /api/residents/{id}", [200, 400, 403, 404, 409]),
        ("POST /api/residents/{id}/approve", [200, 404, 409]),
        ("POST /api/residents/{id}/reject", [200, 400, 404, 409]),
        ("GET /api/contracts", [200]),
        ("GET /api/contracts/{id}", [200, 403, 404]),
        ("POST /api/contracts", [201, 400, 404, 409]),
        ("POST /api/contracts/{id}/terminate", [200, 400, 404, 409]),
    ];

    [Fact]
    public async Task Swagger_documents_every_housing_endpoint()
    {
        await using var factory = TestHost.Create(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = "Host=localhost;Database=swagger_only",
            ["Jwt:Key"] = TestHost.RandomJwtKey(),
        });

        var json = await factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        using var doc = JsonDocument.Parse(json);

        HousingOperations.Should().HaveCount(29);
        foreach (var (name, statuses) in HousingOperations)
        {
            var (method, path) = (name.Split(' ')[0].ToLowerInvariant(), name.Split(' ')[1]);
            var operation = doc.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);

            operation.TryGetProperty("summary", out var summary).Should().BeTrue(name);
            summary.GetString().Should().NotBeNullOrWhiteSpace(name);
            operation.TryGetProperty("description", out var description).Should().BeTrue(name);
            description.GetString().Should().NotBeNullOrWhiteSpace(name);

            var expected = path.StartsWith("/api/auth/") ? statuses : statuses.Union([401, 403]);
            operation.GetProperty("responses").EnumerateObject().Select(r => int.Parse(r.Name))
                .Should().Contain(expected, name);
        }
    }

    [Fact]
    public async Task Swagger_lists_all_registered_routes()
    {
        await using var factory = TestHost.Create(new Dictionary<string, string?>
        {
                ["ConnectionStrings:Default"] = "Host=localhost;Database=swagger_only",
                ["Jwt:Key"] = TestHost.RandomJwtKey(),
            });

        var json = await factory.CreateClient().GetStringAsync("/swagger/v1/swagger.json");
        using var doc = JsonDocument.Parse(json);

        var operations = doc.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(p => p.Value.EnumerateObject().Select(m => $"{m.Name.ToUpperInvariant()} {p.Name}"))
            .ToList();

        operations.Should().BeEquivalentTo(new[]
        {
            "POST /api/auth/register", "POST /api/auth/login",
            "GET /api/buildings", "GET /api/buildings/{id}", "POST /api/buildings", "PUT /api/buildings/{id}", "DELETE /api/buildings/{id}",
            "GET /api/rooms", "GET /api/rooms/{id}", "POST /api/rooms", "PUT /api/rooms/{id}", "DELETE /api/rooms/{id}",
            "GET /api/rooms/{roomId}/beds", "POST /api/rooms/{roomId}/beds", "PUT /api/beds/{id}", "DELETE /api/beds/{id}",
            "GET /api/rooms/{roomId}/furniture", "POST /api/rooms/{roomId}/furniture", "POST /api/furniture/{id}/status", "DELETE /api/furniture/{id}",
            "GET /api/residents", "GET /api/residents/{id}", "PUT /api/residents/{id}",
            "POST /api/residents/{id}/approve", "POST /api/residents/{id}/reject",
            "GET /api/contracts", "GET /api/contracts/{id}", "POST /api/contracts", "POST /api/contracts/{id}/terminate",
            // M2 - Billing
            "GET /api/tariffs", "GET /api/tariffs/{id}", "POST /api/tariffs", "PUT /api/tariffs/{id}",
            "GET /api/readings", "GET /api/readings/{id}", "POST /api/readings", "PUT /api/readings/{id}", "POST /api/readings/import", "GET /api/readings/export",
            "POST /api/invoices/generate", "GET /api/invoices", "GET /api/invoices/{id}",
            "POST /api/invoices/{id}/cancel", "POST /api/invoices/{id}/payments", "GET /api/payments",
            // M3 - Service & Insight
            "GET /api/repairs", "GET /api/repairs/{id}", "POST /api/repairs",
            "POST /api/repairs/{id}/assign", "PATCH /api/repairs/{id}/status",
            "GET /api/repairs/assignable-staff", "GET /api/repairs/available-rooms",
            "GET /api/audit-logs",
            "GET /api/dashboard/summary", "GET /api/dashboard/by-building",
            "GET /api/dashboard/monthly", "GET /api/dashboard/abnormal-usage",
        });
    }
}

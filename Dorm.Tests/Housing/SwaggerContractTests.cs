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

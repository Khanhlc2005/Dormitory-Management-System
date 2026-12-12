using System.Text.Json;
using Dorm.Api.Common;
using Dorm.Application.Common;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service.Entities;
using Dorm.Infrastructure.Persistence;
using Dorm.Tests.Support;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Dorm.Tests.Service;

public class SharedKitAndAuditTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static AppDbContext NewModelContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost;Database=model_only").Options);

    [Fact]
    public void Service_entities_indexes_and_constraints_match_spec()
    {
        using var db = NewModelContext();

        var names = db.Model.GetEntityTypes().Select(e => e.ClrType.Name).ToList();
        names.Should().Contain(["MaintenanceRequest", "Assignment", "RequestStatusHistory", "AuditLog"]);

        // MaintenanceRequest: RequestNo unique, Status stored as string (6 states), Title <= 100, Description <= 1000
        var reqType = db.Model.FindEntityType(typeof(MaintenanceRequest))!;
        reqType.GetIndexes().Should().Contain(i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { "RequestNo" }));
        reqType.FindProperty(nameof(MaintenanceRequest.Status))!.GetProviderClrType().Should().Be(typeof(string));
        reqType.FindProperty(nameof(MaintenanceRequest.Title))!.GetMaxLength().Should().Be(100);
        reqType.FindProperty(nameof(MaintenanceRequest.Description))!.GetMaxLength().Should().Be(1000);
        Enum.GetNames<RepairStatus>().Should().BeEquivalentTo(
            "Submitted", "Assigned", "InProgress", "Completed", "Rejected", "Cancelled");

        // Assignment: filtered unique index on RequestId where IsCurrent = true
        var assignType = db.Model.FindEntityType(typeof(Assignment))!;
        assignType.GetIndexes().Should().Contain(i =>
            i.IsUnique &&
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "RequestId" }) &&
            i.GetFilter() == "\"IsCurrent\" = true");

        // AuditLog: OldValues & NewValues are jsonb
        var auditType = db.Model.FindEntityType(typeof(AuditLog))!;
        auditType.FindProperty(nameof(AuditLog.OldValues))!.GetColumnType().Should().Be("jsonb");
        auditType.FindProperty(nameof(AuditLog.NewValues))!.GetColumnType().Should().Be("jsonb");

        // All FKs on Service entities are Restrict
        var serviceTypes = new[] { typeof(MaintenanceRequest), typeof(Assignment), typeof(RequestStatusHistory), typeof(AuditLog) };
        foreach (var fk in serviceTypes.SelectMany(t => db.Model.FindEntityType(t)!.GetForeignKeys()))
            fk.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void QueryParams_preserves_raw_values_for_validation_and_clamps_effective_paging()
    {
        var q = new QueryParams { Page = -5, PageSize = 500 };
        q.Page.Should().Be(-5);
        q.PageSize.Should().Be(500);
        q.EffectivePage.Should().Be(1);
        q.EffectivePageSize.Should().Be(100);
        q.Skip.Should().Be(0);

        q.PageSize = 0;
        q.PageSize.Should().Be(0);
        q.EffectivePageSize.Should().Be(10);
    }

    [Fact]
    public async Task GlobalExceptionHandler_returns_problem_details_for_404_409_400_500()
    {
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);

        // 404 NotFoundException
        var (status404, body404) = await InvokeHandlerAsync(handler, new NotFoundException("MaintenanceRequest", 99));
        status404.Should().Be(404);
        body404.GetProperty("title").GetString().Should().Be("Not Found");

        // 409 BusinessRuleException with ruleCode
        var (status409, body409) = await InvokeHandlerAsync(handler, new BusinessRuleException("BR-37", "Chuyển trạng thái không hợp lệ."));
        status409.Should().Be(409);
        body409.GetProperty("ruleCode").GetString().Should().Be("BR-37");
        body409.GetProperty("detail").GetString().Should().Contain("BR-37");

        // 400 ValidationException
        var valEx = new ValidationException([new ValidationFailure("Title", "Bắt buộc nhập tiêu đề.")]);
        var (status400, body400) = await InvokeHandlerAsync(handler, valEx);
        status400.Should().Be(400);
        body400.GetProperty("errors").GetProperty("Title")[0].GetString().Should().Be("Bắt buộc nhập tiêu đề.");

        // 500 Unexpected exception does not leak internal message
        var (status500, body500) = await InvokeHandlerAsync(handler, new Exception("Secret DB connection details"));
        status500.Should().Be(500);
        body500.ToString().Should().NotContain("Secret DB connection details");

        // 409 Postgres unique violation (23505) mapped from DbUpdateException
        var pgEx = new PostgresException("duplicate key", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation);
        var (status23505, body23505) = await InvokeHandlerAsync(handler, new DbUpdateException("unique", pgEx));
        status23505.Should().Be(409);
        body23505.GetProperty("title").GetString().Should().Be("Conflict");

        // EscapeLike protects % and _ wildcards
        VietnamTime.EscapeLike("100%_test\\a").Should().Be("100\\%\\_test\\\\a");
    }

    [DockerFact]
    public async Task AuditSaveChangesInterceptor_logs_create_update_strips_secrets_and_blocks_audit_mutation()
    {
        var userAccessor = new FakeCurrentUserAccessor(userId: null, ipAddress: "127.0.0.1");
        var interceptor = new AuditSaveChangesInterceptor(userAccessor);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(pg.ConnectionString)
            .AddInterceptors(interceptor)
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();

        // 1. Create entity -> timestamps stamped + AuditLog created with real PK
        var building = new Building { Code = $"AUD{Guid.NewGuid().ToString("N")[..4].ToUpper()}", Name = "Audit Hall", Address = "1 Test St" };
        db.Buildings.Add(building);
        await db.SaveChangesAsync();

        building.Id.Should().BeGreaterThan(0);
        building.CreatedAt.Should().NotBe(default);
        building.UpdatedAt.Should().NotBe(default);

        var createLog = await db.AuditLogs
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(x => x.EntityName == nameof(Building) && x.EntityId == building.Id.ToString());
        createLog.Should().NotBeNull();
        createLog!.Action.Should().Be("Create");
        createLog.IpAddress.Should().Be("127.0.0.1");
        createLog.NewValues.Should().Contain("Audit Hall");

        // 2. Update entity with custom action -> OldValues & NewValues captured
        using (userAccessor.BeginAction("UpdateBuildingTest"))
        {
            building.Name = "Audit Hall Renamed";
            await db.SaveChangesAsync();
        }

        var updateLog = await db.AuditLogs
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(x => x.EntityName == nameof(Building) && x.EntityId == building.Id.ToString() && x.Action == "UpdateBuildingTest");
        updateLog.Should().NotBeNull();
        updateLog!.OldValues.Should().Contain("Audit Hall");
        updateLog.NewValues.Should().Contain("Audit Hall Renamed");

        // 3. Sensitive fields on AppUser are never logged
        var user = new AppUser
        {
            UserName = $"audit_{Guid.NewGuid():N}@dorm.test",
            Email = $"audit_{Guid.NewGuid():N}@dorm.test",
            FullName = "Audit User",
            PasswordHash = "SUPER_SECRET_HASH_123"
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var userLog = await db.AuditLogs
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(x => x.EntityName == nameof(AppUser) && x.EntityId == user.Id.ToString());
        userLog.Should().NotBeNull();
        userLog!.NewValues.Should().NotContain("SUPER_SECRET_HASH_123");
        userLog.NewValues.Should().NotContain("PasswordHash");

        // 4. BR-41: AuditLog cannot be modified or deleted
        createLog.Action = "Tampered";
        var act = async () => await db.SaveChangesAsync();
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*BR-41*");
    }

    private static async Task<(int StatusCode, JsonElement Body)> InvokeHandlerAsync(GlobalExceptionHandler handler, Exception ex)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = "GET";
        ctx.Request.Path = "/api/test";
        ctx.Response.Body = new MemoryStream();

        await handler.TryHandleAsync(ctx, ex, CancellationToken.None);

        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        var doc = await JsonDocument.ParseAsync(ctx.Response.Body);
        return (ctx.Response.StatusCode, doc.RootElement.Clone());
    }

    private sealed class FakeCurrentUserAccessor(int? userId, string? ipAddress) : ICurrentUserAccessor
    {
        public int? UserId { get; } = userId;
        public string? IpAddress { get; } = ipAddress;
        public string? CurrentAction { get; private set; }

        public IDisposable BeginAction(string actionName)
        {
            var prev = CurrentAction;
            CurrentAction = actionName;
            return new Scope(() => CurrentAction = prev);
        }

        private sealed class Scope(Action onDispose) : IDisposable
        {
            public void Dispose() => onDispose();
        }
    }
}

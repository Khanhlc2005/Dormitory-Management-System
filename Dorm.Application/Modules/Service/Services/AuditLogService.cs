using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Service.Services;

public sealed class AuditLogService(AppDbContext db) : IAuditLogService
{
    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogListQuery query, CancellationToken ct = default)
    {
        var q = db.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            var entity = query.EntityName.Trim();
            q = q.Where(a => EF.Functions.ILike(a.EntityName, entity));
        }

        if (query.UserId.HasValue)
        {
            q = q.Where(a => a.UserId == query.UserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            var eid = $"%{query.EntityId.Trim()}%";
            q = q.Where(a => EF.Functions.ILike(a.EntityId, eid));
        }

        // Moc thoi gian theo gio Asia/Ho_Chi_Minh (UTC+7), quy doi sang UTC (muc 8.2).
        if (query.From.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(query.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-7);
            q = q.Where(a => a.Timestamp >= fromUtc);
        }

        if (query.To.HasValue)
        {
            var toUtcExclusive = DateTime.SpecifyKind(query.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-7);
            q = q.Where(a => a.Timestamp < toUtcExclusive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = $"%{query.Search.Trim()}%";
            q = q.Where(a =>
                EF.Functions.ILike(a.Action, term) ||
                EF.Functions.ILike(a.EntityName, term) ||
                EF.Functions.ILike(a.EntityId, term));
        }

        var projected = q
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Id)
            .Select(a => new AuditLogDto(
                a.Id,
                a.UserId,
                a.User != null ? a.User.FullName : null,
                a.User != null ? a.User.Email : null,
                a.Action,
                a.EntityName,
                a.EntityId,
                a.OldValues,
                a.NewValues,
                a.Timestamp,
                a.IpAddress));

        return await projected.ToPagedResultAsync(query, ct);
    }
}

using Dorm.Application.Common;

namespace Dorm.Application.Modules.Service.Dtos;

public class AuditLogListQuery : QueryParams
{
    public string? EntityName { get; set; }
    public int? UserId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? EntityId { get; set; }
}

public record AuditLogDto(
    int Id,
    int? UserId,
    string? UserFullName,
    string? UserEmail,
    string Action,
    string EntityName,
    string EntityId,
    string? OldValues,
    string? NewValues,
    DateTime Timestamp,
    string? IpAddress);

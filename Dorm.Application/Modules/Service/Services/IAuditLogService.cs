using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;

namespace Dorm.Application.Modules.Service.Services;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> ListAsync(AuditLogListQuery query, CancellationToken ct = default);
}

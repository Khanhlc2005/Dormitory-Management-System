using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Application.Modules.Service.Services;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Service;

[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = Roles.DormitoryAdmin + "," + Roles.Manager)]
public class AuditLogsController(IAuditLogService auditLogs) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List([FromQuery] AuditLogListQuery query, CancellationToken ct)
    {
        var result = await auditLogs.ListAsync(query, ct);
        return Ok(result);
    }
}

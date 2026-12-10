using Dorm.Application.Modules.Service.Dtos;
using Dorm.Application.Modules.Service.Services;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Service;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = Roles.ReadMasterData)]
public class DashboardController(IReportService reports) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Summary([FromQuery] DashboardQuery query, CancellationToken ct) =>
        Ok(await reports.GetSummaryAsync(query, ct));

    [HttpGet("by-building")]
    [ProducesResponseType(typeof(DashboardByBuildingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ByBuilding([FromQuery] DashboardQuery query, CancellationToken ct) =>
        Ok(await reports.GetByBuildingAsync(query, ct));

    [HttpGet("monthly")]
    [ProducesResponseType(typeof(IReadOnlyList<MonthlyReportPointDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Monthly([FromQuery] DashboardQuery query, CancellationToken ct) =>
        Ok(await reports.GetMonthlyAsync(query, ct));

    [HttpGet("abnormal-usage")]
    [ProducesResponseType(typeof(IReadOnlyList<AbnormalUsageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AbnormalUsage([FromQuery] DashboardQuery query, CancellationToken ct) =>
        Ok(await reports.GetAbnormalUsageAsync(query, ct));
}

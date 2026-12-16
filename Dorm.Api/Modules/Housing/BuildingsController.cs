using Dorm.Api.Modules.Housing._Temp;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

/// <summary>Controller mong: chi phan quyen + goi service. Mau chuan xem docs/CRUD-PATTERN.md.</summary>
[ApiController]
[Route("api/buildings")]
[HousingExceptionFilter]
[ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(void), StatusCodes.Status403Forbidden)]
public class BuildingsController(IBuildingService buildings) : ControllerBase
{
    [EndpointSummary("List buildings")]
    [EndpointDescription("Roles: DormitoryAdmin, MaintenanceStaff, FinanceOfficer, Manager. Supports search, sort, order, page, pageSize and status (Active by default, Inactive or All; the older isActive wins when sent); includes total rooms and total capacity.")]
    [HttpGet]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(PagedResult<BuildingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<BuildingDto>>> List([FromQuery] BuildingListQuery query, CancellationToken ct) =>
        Ok(await buildings.ListAsync(query, ct));

    [EndpointSummary("Get a building")]
    [EndpointDescription("Roles: DormitoryAdmin, MaintenanceStaff, FinanceOfficer, Manager.")]
    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(BuildingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BuildingDto>> Get(int id, CancellationToken ct) =>
        Ok(await buildings.GetAsync(id, ct));

    [EndpointSummary("Create a building")]
    [EndpointDescription("Admin only (DormitoryAdmin). Code is unique (409).")]
    [HttpPost]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BuildingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BuildingDto>> Create([FromBody] CreateBuildingRequest request, CancellationToken ct)
    {
        var dto = await buildings.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = dto.Id }, dto);
    }

    [EndpointSummary("Update a building")]
    [EndpointDescription("Admin only (DormitoryAdmin). Setting isActive=false is rejected while an active contract has not ended (BR-05).")]
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BuildingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BuildingDto>> Update(int id, [FromBody] UpdateBuildingRequest request, CancellationToken ct) =>
        Ok(await buildings.UpdateAsync(id, request, ct));

    [EndpointSummary("Delete a building")]
    [EndpointDescription("Admin only (DormitoryAdmin). Hard delete only while the building has no rooms; otherwise 409 (BR-05) asking to delete the rooms first or set it Inactive via PUT. Never deactivates by itself (D-101).")]
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await buildings.DeleteAsync(id, ct);
        return NoContent();
    }
}

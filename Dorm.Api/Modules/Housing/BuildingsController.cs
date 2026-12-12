using Dorm.Api.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing._Temp;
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
public class BuildingsController(IBuildingService buildings) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(PagedResult<BuildingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<BuildingDto>>> List([FromQuery] BuildingListQuery query, CancellationToken ct) =>
        Ok(await buildings.ListAsync(query, ct));

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(BuildingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BuildingDto>> Get(int id, CancellationToken ct) =>
        Ok(await buildings.GetAsync(id, ct));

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

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BuildingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BuildingDto>> Update(int id, [FromBody] UpdateBuildingRequest request, CancellationToken ct) =>
        Ok(await buildings.UpdateAsync(id, request, ct));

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

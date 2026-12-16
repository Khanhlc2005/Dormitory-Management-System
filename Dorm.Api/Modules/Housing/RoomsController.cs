using Dorm.Api.Modules.Housing._Temp;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

[ApiController]
[Route("api/rooms")]
[HousingExceptionFilter]
[ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(void), StatusCodes.Status403Forbidden)]
public class RoomsController(IRoomService rooms) : ControllerBase
{
    [EndpointSummary("List rooms")]
    [EndpointDescription("Roles: DormitoryAdmin, MaintenanceStaff, FinanceOfficer, Manager. Supports search, sort, order, page, pageSize, buildingId and status (Active by default, Inactive or All; the older isActive wins when sent). With from and to (together), each room has isAvailable for that period (room and building active and a free place on every day, D-99); available=true keeps only those rooms.")]
    [HttpGet]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(PagedResult<RoomDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<RoomDto>>> List([FromQuery] RoomListQuery query, CancellationToken ct) =>
        Ok(await rooms.ListAsync(query, ct));

    [EndpointSummary("Get a room")]
    [EndpointDescription("Roles: DormitoryAdmin, MaintenanceStaff, FinanceOfficer, Manager. currentOccupants counts the contracts covering today in Asia/Ho_Chi_Minh and isOccupied means currentOccupants has reached capacity (BR-06, D-99).")]
    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(RoomDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomDto>> Get(int id, CancellationToken ct) =>
        Ok(await rooms.GetAsync(id, ct));

    [EndpointSummary("Create a room")]
    [EndpointDescription("Admin only (DormitoryAdmin). Capacity is between 1 and 20 (BR-01); RoomNumber is unique within a building; a deactivated building takes no new rooms (BR-05).")]
    [HttpPost]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(RoomDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomDto>> Create([FromBody] CreateRoomRequest request, CancellationToken ct)
    {
        var dto = await rooms.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = dto.Id }, dto);
    }

    [EndpointSummary("Update a room")]
    [EndpointDescription("Admin only (DormitoryAdmin). Capacity cannot go below the largest number of overlapping contracts from today (BR-02); deactivation is blocked by unfinished contracts (BR-05).")]
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(RoomDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomDto>> Update(int id, [FromBody] UpdateRoomRequest request, CancellationToken ct) =>
        Ok(await rooms.UpdateAsync(id, request, ct));

    [EndpointSummary("Delete a room")]
    [EndpointDescription("Admin only (DormitoryAdmin). Hard delete (with its furniture) only while nothing refers to the room: no contracts, invoices, readings or repair requests. Otherwise 409 (BR-05) asking to set it Inactive via PUT. Never deactivates by itself (D-101).")]
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await rooms.DeleteAsync(id, ct);
        return NoContent();
    }
}

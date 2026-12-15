using Dorm.Api.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

[ApiController]
[HousingExceptionFilter]
[ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(void), StatusCodes.Status403Forbidden)]
public class FurnitureController(IFurnitureService furniture) : ControllerBase
{
    [EndpointSummary("List the furniture of a room")]
    [EndpointDescription("Roles: DormitoryAdmin, MaintenanceStaff, FinanceOfficer, Manager. One row per item name and status (Available or Broken).")]
    [HttpGet("api/rooms/{roomId:int}/furniture")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(IReadOnlyList<FurnitureDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<FurnitureDto>>> List(int roomId, CancellationToken ct) =>
        Ok(await furniture.ListAsync(roomId, ct));

    [EndpointSummary("Add furniture to a room")]
    [EndpointDescription("Admin only (DormitoryAdmin). Status defaults to Available. The same name (case-insensitive) and status adds to the existing row; 409 when a row would pass 999 (D-100).")]
    [HttpPost("api/rooms/{roomId:int}/furniture")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(FurnitureDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FurnitureDto>> Add(int roomId, [FromBody] AddFurnitureRequest request, CancellationToken ct)
    {
        var dto = await furniture.AddAsync(roomId, request, ct);
        return Created($"/api/rooms/{roomId}/furniture", dto);
    }

    [EndpointSummary("Move furniture to another status")]
    [EndpointDescription("Admin only (DormitoryAdmin). Moves quantity items to status: a partial move splits the row, a full move changes it or merges into the row that already has that status. 409 when quantity exceeds the row, the status is unchanged, or a merge would pass 999.")]
    [HttpPost("api/furniture/{id:int}/status")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(FurnitureDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FurnitureDto>> ChangeStatus(int id, [FromBody] ChangeFurnitureStatusRequest request, CancellationToken ct) =>
        Ok(await furniture.ChangeStatusAsync(id, request, ct));

    [EndpointSummary("Delete a furniture row")]
    [EndpointDescription("Admin only (DormitoryAdmin). Removes the whole row.")]
    [HttpDelete("api/furniture/{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await furniture.DeleteAsync(id, ct);
        return NoContent();
    }
}

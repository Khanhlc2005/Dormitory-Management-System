using Dorm.Api.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

[ApiController]
[HousingExceptionFilter]
public class BedsController(IBedService beds) : ControllerBase
{
    [HttpGet("api/rooms/{roomId:int}/beds")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(IReadOnlyList<BedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BedDto>>> List(int roomId, [FromQuery] BedListQuery query, CancellationToken ct) =>
        Ok(await beds.ListAsync(roomId, query, ct));

    [HttpPost("api/rooms/{roomId:int}/beds")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BedDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BedDto>> Create(int roomId, [FromBody] CreateBedRequest request, CancellationToken ct)
    {
        var dto = await beds.CreateAsync(roomId, request, ct);
        // Khong co GET /api/beds/{id}: Location tro ve danh sach giuong cua phong.
        return Created($"/api/rooms/{roomId}/beds", dto);
    }

    [HttpPut("api/beds/{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BedDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BedDto>> Update(int id, [FromBody] UpdateBedRequest request, CancellationToken ct) =>
        Ok(await beds.UpdateAsync(id, request, ct));

    [HttpDelete("api/beds/{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await beds.DeleteAsync(id, ct);
        return NoContent();
    }
}

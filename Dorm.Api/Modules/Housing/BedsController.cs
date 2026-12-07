using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

[ApiController]
public class BedsController : ControllerBase
{
    [HttpGet("api/rooms/{roomId:int}/beds")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(IReadOnlyList<BedDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult List(int roomId, [FromQuery] BedListQuery query) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPost("api/rooms/{roomId:int}/beds")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BedDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Create(int roomId, [FromBody] CreateBedRequest request) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPut("api/beds/{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(BedDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Update(int id, [FromBody] UpdateBedRequest request) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpDelete("api/beds/{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Delete(int id) => StatusCode(StatusCodes.Status501NotImplemented);
}

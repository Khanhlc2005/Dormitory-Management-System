using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

[ApiController]
[Route("api/rooms")]
public class RoomsController : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(PagedResult<RoomDto>), StatusCodes.Status200OK)]
    public IActionResult List([FromQuery] RoomListQuery query) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(RoomDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult Get(int id) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPost]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(RoomDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Create([FromBody] CreateRoomRequest request) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(RoomDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Update(int id, [FromBody] UpdateRoomRequest request) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Delete(int id) => StatusCode(StatusCodes.Status501NotImplemented);
}

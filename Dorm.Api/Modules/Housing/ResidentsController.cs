using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

[ApiController]
[Route("api/residents")]
public class ResidentsController : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(PagedResult<ResidentDto>), StatusCodes.Status200OK)]
    public IActionResult List([FromQuery] ResidentListQuery query) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult Get(int id) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin + "," + Roles.Resident)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Update(int id, [FromBody] UpdateResidentRequest request) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Approve(int id, [FromBody] ApproveResidentRequest? request) => StatusCode(StatusCodes.Status501NotImplemented);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public IActionResult Reject(int id, [FromBody] RejectResidentRequest request) => StatusCode(StatusCodes.Status501NotImplemented);
}

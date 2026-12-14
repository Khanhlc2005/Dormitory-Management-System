using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

/// <summary>Controller mong. Resident bi loc theo UserId trong token (claim "sub", D-16).</summary>
[ApiController]
[Route("api/residents")]
public class ResidentsController(IResidentService residents, ICurrentUserAccessor currentUser) : ControllerBase
{
    /// <summary>null khi token khong co "sub" hop le: action tra 401.</summary>
    private ResidentCaller? Caller() =>
        currentUser.UserId is { } id ? new ResidentCaller(id, User.IsInRole(Roles.Resident)) : null;

    [HttpGet]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(PagedResult<ResidentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ResidentDto>>> List([FromQuery] ResidentListQuery query, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await residents.ListAsync(query, caller, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ResidentDto>> Get(int id, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await residents.GetAsync(id, caller, ct));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.DormitoryAdmin + "," + Roles.Resident)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResidentDto>> Update(int id, [FromBody] UpdateResidentRequest request, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await residents.UpdateAsync(id, request, caller, ct));
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResidentDto>> Approve(int id, [FromBody] ApproveResidentRequest? request, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await residents.ApproveAsync(id, request ?? new ApproveResidentRequest(null), caller, ct));
    }

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResidentDto>> Reject(int id, [FromBody] RejectResidentRequest request, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await residents.RejectAsync(id, request, caller, ct));
    }
}

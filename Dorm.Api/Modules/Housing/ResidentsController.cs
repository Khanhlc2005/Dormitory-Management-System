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
[ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(void), StatusCodes.Status403Forbidden)]
public class ResidentsController(IResidentService residents, ICurrentUserAccessor currentUser) : ControllerBase
{
    /// <summary>null khi token khong co "sub" hop le: action tra 401.</summary>
    private ResidentCaller? Caller() =>
        currentUser.UserId is { } id ? new ResidentCaller(id, User.IsInRole(Roles.Resident)) : null;

    [EndpointSummary("List resident profiles")]
    [EndpointDescription("Roles: DormitoryAdmin, FinanceOfficer, Manager; a Resident sees only their own data. Search by name, student code or email; filter by status.")]
    [HttpGet]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(PagedResult<ResidentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ResidentDto>>> List([FromQuery] ResidentListQuery query, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await residents.ListAsync(query, caller, ct));
    }

    [EndpointSummary("Get a resident profile")]
    [EndpointDescription("Roles: DormitoryAdmin, FinanceOfficer, Manager; a Resident sees only their own data. A Resident asking for another profile gets 403.")]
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

    [EndpointSummary("Update a resident profile")]
    [EndpointDescription("Roles: DormitoryAdmin, Resident (own profile only, status and student code unchanged). BR-10 validation. Status can only move Approved to Inactive, and not while a contract has not ended (BR-09).")]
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

    [EndpointSummary("Approve a pending resident")]
    [EndpointDescription("Admin only (DormitoryAdmin). Only from Pending (BR-08); written to the audit log.")]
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

    [EndpointSummary("Reject a pending resident")]
    [EndpointDescription("Admin only (DormitoryAdmin). Only from Pending, reviewNote is required, Rejected is final (BR-08). Example: {\"reviewNote\":\"Student code does not match\"} returns 200 with status Rejected.")]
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

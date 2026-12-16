using Dorm.Application.Common;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Housing;

/// <summary>
/// Hop dong gan giuong (BR-11 den BR-16). Khong co endpoint sua ngay: muon doi thi Terminate (BR-16).
/// Resident chi thay hop dong cua minh.
/// </summary>
[ApiController]
[Route("api/contracts")]
[ProducesResponseType(typeof(void), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(void), StatusCodes.Status403Forbidden)]
public class ContractsController(IContractService contracts, ICurrentUserAccessor currentUser) : ControllerBase
{
    /// <summary>null khi token khong co "sub" hop le: action tra 401.</summary>
    private ResidentCaller? Caller() =>
        currentUser.UserId is { } id ? new ResidentCaller(id, User.IsInRole(Roles.Resident)) : null;

    [EndpointSummary("List contracts")]
    [EndpointDescription("Roles: DormitoryAdmin, FinanceOfficer, Manager; a Resident sees only their own data. Filter by residentId, roomId, status (Active, Terminated, Expired). Expired is computed from the end date (BR-16).")]
    [HttpGet]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(PagedResult<ContractDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ContractDto>>> List([FromQuery] ContractListQuery query, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await contracts.ListAsync(query, caller, ct));
    }

    [EndpointSummary("Get a contract")]
    [EndpointDescription("Roles: DormitoryAdmin, FinanceOfficer, Manager; a Resident sees only their own data. A Resident asking for another contract gets 403.")]
    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(ContractDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractDto>> Get(int id, CancellationToken ct)
    {
        if (Caller() is not { } caller) return Unauthorized();
        return Ok(await contracts.GetAsync(id, caller, ct));
    }

    /// <summary>Tao hop dong. 409: BR-04, BR-05, BR-09, BR-11, BR-12 (ruleCode). 400: BR-13.</summary>
    [EndpointSummary("Create a contract for a room")]
    [EndpointDescription("Admin only (DormitoryAdmin). 409 ruleCode: BR-05, BR-09, BR-11 (the room is full on some day of the period), BR-12. 400: BR-13 (at most 12 months). Runs in a locking transaction (BR-14). Example: {\"residentId\":1,\"roomId\":1,\"startDate\":\"2027-01-01\",\"endDate\":\"2027-06-30\"} returns 201; monthlyRent is copied from the room.")]
    [HttpPost]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(ContractDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractDto>> Create([FromBody] CreateContractRequest request, CancellationToken ct)
    {
        var dto = await contracts.CreateAsync(request, ct);
        return Created($"/api/contracts/{dto.Id}", dto);
    }

    /// <summary>Cham dut hop dong (BR-15): terminatedAt trong [startDate, endDate], bat buoc ly do.</summary>
    [EndpointSummary("Terminate a contract")]
    [EndpointDescription("Admin only (DormitoryAdmin). terminatedAt within [startDate, endDate] and reason required (BR-15). Contract dates cannot be edited otherwise (BR-16). Example: {\"terminatedAt\":\"2027-03-31\",\"reason\":\"Moving out\"} returns 200 with status Terminated.")]
    [HttpPost("{id:int}/terminate")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(ContractDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractDto>> Terminate(int id, [FromBody] TerminateContractRequest request, CancellationToken ct) =>
        Ok(await contracts.TerminateAsync(id, request, ct));
}

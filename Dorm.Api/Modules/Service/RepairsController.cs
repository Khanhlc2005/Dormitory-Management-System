using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Application.Modules.Service.Services;
using Dorm.Infrastructure.Modules.Access;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Service;

[ApiController]
[Route("api/repairs")]
[Authorize]
public class RepairsController(
    IRepairService repairs,
    IValidator<CreateRepairRequest> createValidator,
    IValidator<AssignRepairRequest> assignValidator,
    IValidator<ChangeRepairStatusRequest> statusValidator) : ControllerBase
{
    private const string ViewRoles =
        Roles.DormitoryAdmin + "," + Roles.Manager + "," + Roles.MaintenanceStaff + "," + Roles.Resident;

    private const string CreateRoles = Roles.DormitoryAdmin + "," + Roles.Resident;
    private const string StatusRoles = Roles.DormitoryAdmin + "," + Roles.MaintenanceStaff + "," + Roles.Resident;

    [HttpGet]
    [Authorize(Roles = ViewRoles)]
    [ProducesResponseType(typeof(PagedResult<RepairListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] RepairListQuery query, CancellationToken ct)
    {
        var (userId, role) = GetCaller();
        var result = await repairs.ListAsync(query, userId, role, ct);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = ViewRoles)]
    [ProducesResponseType(typeof(RepairDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var (userId, role) = GetCaller();
        var detail = await repairs.GetByIdAsync(id, userId, role, ct);
        return Ok(detail);
    }

    [HttpPost]
    [Authorize(Roles = CreateRoles)]
    [ProducesResponseType(typeof(RepairDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateRepairRequest request, CancellationToken ct)
    {
        await createValidator.ValidateAndThrowAsync(request, ct);
        var (userId, role) = GetCaller();
        var created = await repairs.CreateAsync(request, userId, role, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPost("{id:int}/assign")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(RepairDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Assign(int id, [FromBody] AssignRepairRequest request, CancellationToken ct)
    {
        await assignValidator.ValidateAndThrowAsync(request, ct);
        var (userId, _) = GetCaller();
        var updated = await repairs.AssignAsync(id, request, userId, ct);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = StatusRoles)]
    [ProducesResponseType(typeof(RepairDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(int id, [FromBody] ChangeRepairStatusRequest request, CancellationToken ct)
    {
        await statusValidator.ValidateAndThrowAsync(request, ct);
        var (userId, role) = GetCaller();
        var updated = await repairs.ChangeStatusAsync(id, request, userId, role, ct);
        return Ok(updated);
    }

    [HttpGet("assignable-staff")]
    [Authorize(Roles = Roles.DormitoryAdmin)]
    [ProducesResponseType(typeof(IReadOnlyList<AssignableStaffDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AssignableStaff(CancellationToken ct) =>
        Ok(await repairs.GetAssignableStaffAsync(ct));

    [HttpGet("available-rooms")]
    [Authorize(Roles = CreateRoles)]
    [ProducesResponseType(typeof(IReadOnlyList<RepairRoomOptionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AvailableRooms(CancellationToken ct)
    {
        var (userId, role) = GetCaller();
        return Ok(await repairs.GetAvailableRoomsAsync(userId, role, ct));
    }

    /// <summary>Gia dinh moi user trong he thong chi co 1 role (xem DECISIONS.md).</summary>
    private (int UserId, string Role) GetCaller()
    {
        var sub = User.FindFirst("sub")?.Value;
        var role = User.FindFirst("role")?.Value;
        if (!int.TryParse(sub, out var userId) || string.IsNullOrWhiteSpace(role))
            throw new UnauthorizedException();
        return (userId, role);
    }
}

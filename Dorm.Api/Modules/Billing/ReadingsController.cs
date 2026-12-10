using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Infrastructure.Modules.Access;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

/// <summary>UC09 - Record Utility Reading (nhap tay). Ghi: DormitoryAdmin, MaintenanceStaff. Doc: them FinanceOfficer, Manager.</summary>
[ApiController]
[Route("api/readings")]
public class ReadingsController(
    IReadingService readings,
    IValidator<CreateReadingRequest> createValidator,
    IValidator<UpdateReadingRequest> updateValidator) : ControllerBase
{
    private const string WriteRoles = Roles.DormitoryAdmin + "," + Roles.MaintenanceStaff;

    [HttpGet]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(PagedResult<ReadingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] ReadingListQuery query, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(query.UtilityType) && !UtilityTypeNames.IsValid(query.UtilityType))
            ModelState.AddModelError(nameof(query.UtilityType), "UtilityType phai la Electricity hoac Water.");
        if (!string.IsNullOrWhiteSpace(query.Month) && !MonthText.TryParse(query.Month, out _))
            ModelState.AddModelError(nameof(query.Month), "Month phai dang yyyy-MM.");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        return Ok(await readings.ListAsync(query, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadMasterData)]
    [ProducesResponseType(typeof(ReadingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var dto = await readings.GetAsync(id, ct);
        return dto is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Khong tim thay chi so.")
            : Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = WriteRoles)]
    [ProducesResponseType(typeof(ReadingDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateReadingRequest request, CancellationToken ct)
    {
        var validation = await createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        if (CurrentUserId() is not { } userId) return Unauthorized();

        var result = await readings.CreateAsync(request, userId, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = WriteRoles)]
    [ProducesResponseType(typeof(ReadingDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateReadingRequest request, CancellationToken ct)
    {
        var validation = await updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        if (CurrentUserId() is not { } userId) return Unauthorized();

        var result = await readings.UpdateAsync(id, request, userId, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);
    }

    /// <summary>D-16: id user nam trong claim "sub".</summary>
    private int? CurrentUserId() => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    private IActionResult ToValidationProblem(FluentValidation.Results.ValidationResult validation)
    {
        foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
        return ValidationProblem(ModelState);
    }
}

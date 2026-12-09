using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

/// <summary>UC08 - Manage Tariff.</summary>
[ApiController]
[Route("api/tariffs")]
public class TariffsController(
    ITariffService tariffs,
    IValidator<CreateTariffRequest> createValidator,
    IValidator<UpdateTariffRequest> updateValidator) : ControllerBase
{
    private const string ReadRoles = Roles.FinanceOfficer + "," + Roles.Manager + "," + Roles.DormitoryAdmin;

    [HttpGet]
    [Authorize(Roles = ReadRoles)]
    [ProducesResponseType(typeof(PagedResult<TariffDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] TariffListQuery query, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(query.UtilityType) && !Enum.TryParse<UtilityType>(query.UtilityType, true, out _))
        {
            ModelState.AddModelError(nameof(query.UtilityType), "UtilityType phai la Electricity hoac Water.");
            return ValidationProblem(ModelState);
        }
        return Ok(await tariffs.ListAsync(query, ct));
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = ReadRoles)]
    [ProducesResponseType(typeof(TariffDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var dto = await tariffs.GetAsync(id, ct);
        return dto is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "Khong tim thay tariff.")
            : Ok(dto);
    }

    [HttpPost]
    [Authorize(Roles = Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(TariffDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateTariffRequest request, CancellationToken ct)
    {
        var validation = await createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);

        var result = await tariffs.CreateAsync(request, CurrentUserId(), ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : Problem(statusCode: result.StatusCode, title: result.Title);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(TariffDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTariffRequest request, CancellationToken ct)
    {
        var validation = await updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);

        var result = await tariffs.UpdateAsync(id, request, CurrentUserId(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : Problem(statusCode: result.StatusCode, title: result.Title);
    }

    /// <summary>D-16: id user nam trong claim "sub".</summary>
    private int? CurrentUserId() => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    private IActionResult ToValidationProblem(FluentValidation.Results.ValidationResult validation)
    {
        foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
        return ValidationProblem(ModelState);
    }
}

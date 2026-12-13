using Dorm.Application.Common;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Infrastructure.Modules.Access;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

/// <summary>UC12 sinh hoa don, UC13 huy, UC14 ghi thanh toan; xem hoa don (Resident chi thay cua minh).</summary>
[ApiController]
[Route("api/invoices")]
public class InvoicesController(
    IInvoiceService invoices,
    IPaymentService payments,
    IValidator<GenerateInvoicesRequest> generateValidator,
    IValidator<InvoiceListQuery> listValidator,
    IValidator<CancelInvoiceRequest> cancelValidator,
    IValidator<CreatePaymentRequest> paymentValidator) : ControllerBase
{
    /// <summary>Admin, Finance, Manager xem tat ca; Resident chi hoa don cua minh.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(PagedResult<InvoiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] InvoiceListQuery query, CancellationToken ct)
    {
        var validation = await listValidator.ValidateAsync(query, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        if (Viewer() is not { } viewer) return Unauthorized();
        return Ok(await invoices.ListAsync(query, viewer, ct));
    }

    /// <summary>Chi tiet kem dong hoa don va thanh toan. Resident xem hoa don nguoi khac -> 403.</summary>
    [HttpGet("{id:int}")]
    [Authorize(Roles = Roles.ReadPeopleData)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        if (Viewer() is not { } viewer) return Unauthorized();
        return ToResult(await invoices.GetAsync(id, viewer, ct));
    }

    /// <summary>
    /// Sinh hoa don cho thang da ket thuc (BR-25). Idempotent (BR-30): hop dong da co hoa don chua huy thi bo qua.
    /// Tra ve hoa don moi, so bo qua, phong thieu chi so (missing) va phong trong co tieu thu (vacant) (BR-29).
    /// </summary>
    [HttpPost("generate")]
    [Authorize(Roles = Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(GenerateInvoicesResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Generate([FromBody] GenerateInvoicesRequest request, CancellationToken ct)
    {
        var validation = await generateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        return ToResult(await invoices.GenerateAsync(request, ct));
    }

    /// <summary>UC13: huy hoa don chua co thanh toan, bat buoc ly do (BR-31).</summary>
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, [FromBody] CancelInvoiceRequest request, CancellationToken ct)
    {
        var validation = await cancelValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        return ToResult(await invoices.CancelAsync(id, request, ct));
    }

    /// <summary>UC14: ghi thanh toan (BR-33 -> BR-35). Tra ve hoa don sau khi cap nhat.</summary>
    [HttpPost("{id:int}/payments")]
    [Authorize(Roles = Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(InvoiceDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddPayment(int id, [FromBody] CreatePaymentRequest request, CancellationToken ct)
    {
        var validation = await paymentValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ToValidationProblem(validation);
        if (Viewer() is not { } viewer) return Unauthorized();
        return ToResult(await payments.AddAsync(id, request, viewer.UserId, ct));
    }

    /// <summary>D-16: id user trong claim "sub"; D-64: 1 role/user.</summary>
    private InvoiceViewer? Viewer() =>
        int.TryParse(User.FindFirst("sub")?.Value, out var id) ? new InvoiceViewer(id, User.IsInRole(Roles.Resident)) : null;

    private IActionResult ToResult<T>(BillingResult<T> result) => result.IsSuccess
        ? Ok(result.Value)
        : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);

    private IActionResult ToValidationProblem(ValidationResult validation)
    {
        foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
        return ValidationProblem(ModelState);
    }
}

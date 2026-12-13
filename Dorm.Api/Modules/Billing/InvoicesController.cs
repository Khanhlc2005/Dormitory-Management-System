using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Infrastructure.Modules.Access;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

/// <summary>UC12 - Sinh hoa don thang. Chi FinanceOfficer.</summary>
[ApiController]
[Route("api/invoices")]
public class InvoicesController(IInvoiceService invoices, IValidator<GenerateInvoicesRequest> generateValidator) : ControllerBase
{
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
        if (!validation.IsValid)
        {
            foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
            return ValidationProblem(ModelState);
        }

        var result = await invoices.GenerateAsync(request, ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : BillingProblem.Create(this, result.StatusCode!.Value, result.Title, result.RuleCode);
    }
}

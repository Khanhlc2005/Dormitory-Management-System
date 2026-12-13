using Dorm.Application.Common;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Services;
using Dorm.Infrastructure.Modules.Access;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

/// <summary>Danh sach thanh toan theo khoang ngay (gio VN). Chi FinanceOfficer.</summary>
[ApiController]
[Route("api/payments")]
public class PaymentsController(IPaymentService payments, IValidator<PaymentListQuery> listValidator) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = Roles.FinanceOfficer)]
    [ProducesResponseType(typeof(PagedResult<PaymentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> List([FromQuery] PaymentListQuery query, CancellationToken ct)
    {
        var validation = await listValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
            return ValidationProblem(ModelState);
        }
        return Ok(await payments.ListAsync(query, ct));
    }
}

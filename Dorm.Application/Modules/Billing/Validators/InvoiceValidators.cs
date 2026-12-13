using Dorm.Application.Modules.Billing.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Billing.Validators;

public class GenerateInvoicesRequestValidator : AbstractValidator<GenerateInvoicesRequest>
{
    public GenerateInvoicesRequestValidator()
    {
        RuleFor(x => x.Month).NotEmpty()
            .Must(m => MonthText.TryParse(m, out _)).WithMessage("Month phai dang yyyy-MM.");
    }
}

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

/// <summary>Theo docs/CRUD-PATTERN.md (D-53): gia tri la -> 400.</summary>
public class InvoiceListQueryValidator : AbstractValidator<InvoiceListQuery>
{
    public static readonly string[] Sorts = ["month", "dueDate", "total", "invoiceNo"];

    public InvoiceListQueryValidator()
    {
        RuleFor(x => x.Sort).Must(s => s is null || Sorts.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Sort chi nhan: {string.Join(", ", Sorts)}.");
        RuleFor(x => x.Order)
            .Must(o => o is null || o.Equals("asc", StringComparison.OrdinalIgnoreCase) || o.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Order chi nhan asc hoac desc.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Month).Must(m => MonthText.TryParse(m, out _))
            .When(x => !string.IsNullOrWhiteSpace(x.Month)).WithMessage("Month phai dang yyyy-MM.");
        RuleFor(x => x.Status).Must(s => Enum.GetNames<Dorm.Infrastructure.Modules.Billing.Entities.InvoiceStatus>().Contains(s))
            .When(x => !string.IsNullOrWhiteSpace(x.Status)).WithMessage("Status chi nhan Unpaid, PartiallyPaid, Paid, Cancelled.");
    }
}

public class PaymentListQueryValidator : AbstractValidator<PaymentListQuery>
{
    public PaymentListQueryValidator()
    {
        RuleFor(x => x.Sort).Must(s => s is null || s.Equals("paidAt", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Sort chi nhan: paidAt.");
        RuleFor(x => x.Order)
            .Must(o => o is null || o.Equals("asc", StringComparison.OrdinalIgnoreCase) || o.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Order chi nhan asc hoac desc.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From <= x.To).WithMessage("From phai <= To.");
    }
}

public class CancelInvoiceRequestValidator : AbstractValidator<CancelInvoiceRequest>
{
    public CancelInvoiceRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Phai nhap ly do huy (BR-31).").MaximumLength(500);
    }
}

public class CreatePaymentRequestValidator : AbstractValidator<CreatePaymentRequest>
{
    public CreatePaymentRequestValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 0, true)
            .WithMessage("Amount phai > 0, so nguyen dong (BR-33).");
        RuleFor(x => x.Method).Must(m => m is "Cash" or "BankTransfer")
            .WithMessage("Method chi nhan Cash hoac BankTransfer (BR-34).");
        RuleFor(x => x.ReferenceNo).NotEmpty().When(x => x.Method == "BankTransfer")
            .WithMessage("BankTransfer bat buoc ReferenceNo (BR-34).");
        RuleFor(x => x.ReferenceNo).MaximumLength(50);
    }
}

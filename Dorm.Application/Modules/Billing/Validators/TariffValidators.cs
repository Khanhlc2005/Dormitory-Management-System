using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Infrastructure.Modules.Billing.Entities;
using FluentValidation;

namespace Dorm.Application.Modules.Billing.Validators;

public class CreateTariffRequestValidator : AbstractValidator<CreateTariffRequest>
{
    public CreateTariffRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.UtilityType).NotEmpty()
            .Must(v => Enum.TryParse<UtilityType>(v, false, out _))
            .WithMessage("UtilityType phai la Electricity hoac Water.");
        RuleFor(x => x.UnitPrice).GreaterThan(0).PrecisionScale(18, 0, true)
            .WithMessage("UnitPrice phai > 0 va la so nguyen (VND).");
        RuleFor(x => x.EffectiveFrom).NotEmpty();
    }
}

public class UpdateTariffRequestValidator : AbstractValidator<UpdateTariffRequest>
{
    public UpdateTariffRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.UnitPrice).GreaterThan(0).PrecisionScale(18, 0, true)
            .WithMessage("UnitPrice phai > 0 va la so nguyen (VND).");
    }
}

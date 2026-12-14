using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Infrastructure.Modules.Billing.Entities;
using FluentValidation;

namespace Dorm.Application.Modules.Billing.Validators;

/// <summary>Kiem tra ten enum dang chuoi. Khong dung Enum.TryParse vi no nhan ca "5", "1", "Electricity,Water".</summary>
public static class UtilityTypeNames
{
    /// <summary>Chi nhan dung ten Electricity | Water, khong phan biet hoa thuong.</summary>
    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && Enum.GetNames<UtilityType>().Contains(value.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Goi sau khi IsValid = true.</summary>
    public static UtilityType Parse(string value) => Enum.Parse<UtilityType>(value.Trim(), ignoreCase: true);
}

public class CreateTariffRequestValidator : AbstractValidator<CreateTariffRequest>
{
    public CreateTariffRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.UtilityType).Must(UtilityTypeNames.IsValid)
            .WithMessage("UtilityType must be Electricity or Water.");
        RuleFor(x => x.UnitPrice).GreaterThan(0).PrecisionScale(18, 0, true)
            .WithMessage("UnitPrice must be > 0 and a whole number (VND).");
        RuleFor(x => x.EffectiveFrom).NotEmpty();
    }
}

public class UpdateTariffRequestValidator : AbstractValidator<UpdateTariffRequest>
{
    public UpdateTariffRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20);
        RuleFor(x => x.UnitPrice).GreaterThan(0).PrecisionScale(18, 0, true)
            .WithMessage("UnitPrice must be > 0 and a whole number (VND).");
    }
}

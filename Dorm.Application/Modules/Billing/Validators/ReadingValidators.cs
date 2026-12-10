using System.Globalization;
using Dorm.Application.Modules.Billing.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Billing.Validators;

/// <summary>Thang dang yyyy-MM -> ngay 1 cua thang.</summary>
public static class MonthText
{
    public static bool TryParse(string? value, out DateOnly month)
    {
        month = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (!DateOnly.TryParseExact(value.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return false;
        month = d;
        return true;
    }

    public static string Format(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}

public class CreateReadingRequestValidator : AbstractValidator<CreateReadingRequest>
{
    public CreateReadingRequestValidator()
    {
        RuleFor(x => x.RoomId).GreaterThan(0);
        RuleFor(x => x.Month).Must(m => MonthText.TryParse(m, out _))
            .WithMessage("Month phai dang yyyy-MM.");
        RuleFor(x => x.UtilityType).Must(UtilityTypeNames.IsValid)
            .WithMessage("UtilityType phai la Electricity hoac Water.");
        // BR-20 (phia server; DB con CHECK constraint)
        RuleFor(x => x.PreviousReading!.Value).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true)
            .OverridePropertyName(nameof(CreateReadingRequest.PreviousReading))
            .When(x => x.PreviousReading.HasValue)
            .WithMessage("PreviousReading phai >= 0, toi da 2 chu so thap phan (BR-20).");
        RuleFor(x => x.CurrentReading).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true)
            .WithMessage("CurrentReading phai >= 0, toi da 2 chu so thap phan (BR-20).");
        RuleFor(x => x.CurrentReading).GreaterThanOrEqualTo(x => x.PreviousReading!.Value)
            .When(x => x.PreviousReading.HasValue)
            .WithMessage("CurrentReading phai >= PreviousReading (BR-20).");
        RuleFor(x => x.ReadingDate).NotEmpty();
    }
}

public class UpdateReadingRequestValidator : AbstractValidator<UpdateReadingRequest>
{
    public UpdateReadingRequestValidator()
    {
        RuleFor(x => x.CurrentReading).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true)
            .WithMessage("CurrentReading phai >= 0, toi da 2 chu so thap phan (BR-20).");
        RuleFor(x => x.ReadingDate).NotEmpty();
    }
}

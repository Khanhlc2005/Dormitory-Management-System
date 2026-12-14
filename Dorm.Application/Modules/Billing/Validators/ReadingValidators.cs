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
            .WithMessage("Month must be in yyyy-MM format.");
        RuleFor(x => x.UtilityType).Must(UtilityTypeNames.IsValid)
            .WithMessage("UtilityType must be Electricity or Water.");
        // BR-20 (phia server; DB con CHECK constraint)
        RuleFor(x => x.PreviousReading!.Value).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true)
            .OverridePropertyName(nameof(CreateReadingRequest.PreviousReading))
            .When(x => x.PreviousReading.HasValue)
            .WithMessage("PreviousReading must be >= 0 with at most 2 decimal places (BR-20).");
        RuleFor(x => x.CurrentReading).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true)
            .WithMessage("CurrentReading must be >= 0 with at most 2 decimal places (BR-20).");
        RuleFor(x => x.CurrentReading).GreaterThanOrEqualTo(x => x.PreviousReading!.Value)
            .When(x => x.PreviousReading.HasValue)
            .WithMessage("CurrentReading must be >= PreviousReading (BR-20).");
        RuleFor(x => x.ReadingDate).NotEmpty();
    }
}

public class UpdateReadingRequestValidator : AbstractValidator<UpdateReadingRequest>
{
    public UpdateReadingRequestValidator()
    {
        RuleFor(x => x.CurrentReading).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true)
            .WithMessage("CurrentReading must be >= 0 with at most 2 decimal places (BR-20).");
        RuleFor(x => x.ReadingDate).NotEmpty();
    }
}

/// <summary>Theo docs/CRUD-PATTERN.md (D-53): sort chi nhan cot trong whitelist, order asc|desc, pageSize 1..100; sai -> 400.</summary>
public class ReadingListQueryValidator : AbstractValidator<ReadingListQuery>
{
    public static readonly string[] Sorts = ["month", "room", "consumption", "readingDate"];

    public ReadingListQueryValidator()
    {
        RuleFor(x => x.Sort)
            .Must(s => s is null || Sorts.Contains(s, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Sort accepts only: {string.Join(", ", Sorts)}.");
        RuleFor(x => x.Order)
            .Must(o => o is null || o.Equals("asc", StringComparison.OrdinalIgnoreCase) || o.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Order accepts only asc or desc.");
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Month).Must(m => MonthText.TryParse(m, out _))
            .When(x => !string.IsNullOrWhiteSpace(x.Month)).WithMessage("Month must be in yyyy-MM format.");
        RuleFor(x => x.UtilityType).Must(UtilityTypeNames.IsValid)
            .When(x => !string.IsNullOrWhiteSpace(x.UtilityType)).WithMessage("UtilityType must be Electricity or Water.");
    }
}

public class ReadingExportQueryValidator : AbstractValidator<ReadingExportQuery>
{
    public ReadingExportQueryValidator()
    {
        RuleFor(x => x.Month).NotEmpty().Must(m => MonthText.TryParse(m, out _)).WithMessage("Month is required, in yyyy-MM format.");
        RuleFor(x => x.BuildingId).GreaterThan(0).When(x => x.BuildingId is not null);
    }
}

using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Infrastructure.Modules.Housing.Entities;
using FluentValidation;

namespace Dorm.Application.Modules.Housing.Validators;

/// <summary>So ten enum khong phan biet hoa thuong; khong dung Enum.TryParse vi no nhan ca so ("1").</summary>
public static class FurnitureStatusNames
{
    public static bool IsValid(string? value) =>
        value is not null && Enum.GetNames<FurnitureStatus>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static FurnitureStatus Parse(string value) =>
        Enum.GetValues<FurnitureStatus>().Single(s => s.ToString().Equals(value, StringComparison.OrdinalIgnoreCase));
}

public static class FurnitureLimits
{
    public const int MaxNameLength = 100;
    public const int MaxQuantity = 999;
}

public class AddFurnitureRequestValidator : AbstractValidator<AddFurnitureRequest>
{
    public AddFurnitureRequestValidator()
    {
        RuleFor(x => x.Name).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Name is required.")
            .Must(n => n is null || n.Trim().Length <= FurnitureLimits.MaxNameLength)
            .WithMessage($"Name must be at most {FurnitureLimits.MaxNameLength} characters.");
        RuleFor(x => x.Quantity).InclusiveBetween(1, FurnitureLimits.MaxQuantity)
            .WithMessage($"Quantity must be between 1 and {FurnitureLimits.MaxQuantity}.");
        RuleFor(x => x.Status).Must(s => s is null || FurnitureStatusNames.IsValid(s))
            .WithMessage("Status must be Available or Broken.");
    }
}

public class ChangeFurnitureStatusRequestValidator : AbstractValidator<ChangeFurnitureStatusRequest>
{
    public ChangeFurnitureStatusRequestValidator()
    {
        RuleFor(x => x.Status).Must(FurnitureStatusNames.IsValid).WithMessage("Status must be Available or Broken.");
        RuleFor(x => x.Quantity).InclusiveBetween(1, FurnitureLimits.MaxQuantity)
            .WithMessage($"Quantity must be between 1 and {FurnitureLimits.MaxQuantity}.");
    }
}

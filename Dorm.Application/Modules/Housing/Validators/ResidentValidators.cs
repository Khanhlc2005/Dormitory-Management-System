using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Housing.Dtos;
using Dorm.Application.Modules.Housing.Services;
using Dorm.Infrastructure.Modules.Housing.Entities;
using FluentValidation;

namespace Dorm.Application.Modules.Housing.Validators;

/// <summary>BR-10. Khop registerSchema.ts o FE.</summary>
internal static class ResidentFieldRules
{
    private static readonly DateOnly EarliestBirthDate = new(1900, 1, 1);

    public static void ValidFullName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(200);

    public static void ValidPhone<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches(@"^0[0-9]{9}\z").WithMessage("BR-10: The phone number must have 10 digits and start with 0.");

    public static void ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(256)
            .Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+\z").WithMessage("BR-10: Invalid email format.");

    public static void ValidDateOfBirth<T>(this IRuleBuilder<T, DateOnly> rule, TimeProvider clock) =>
        rule.GreaterThanOrEqualTo(EarliestBirthDate).WithMessage("Invalid date of birth.")
            .Must(d => ResidentRules.IsOldEnough(d, HousingTime.Today(clock)))
            .WithMessage($"BR-10: You must be at least {ResidentRules.MinAge} years old.");
}

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator(TimeProvider clock)
    {
        RuleFor(x => x.StudentCode).NotEmpty().MaximumLength(30);
        RuleFor(x => x.FullName).ValidFullName();
        RuleFor(x => x.DateOfBirth).ValidDateOfBirth(clock);
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Email).ValidEmail();
        // Khop mac dinh cua ASP.NET Core Identity (Program.cs chi doi RequiredLength).
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(100)
            .Matches("[a-z]").WithMessage("At least one lowercase letter is required.")
            .Matches("[A-Z]").WithMessage("At least one uppercase letter is required.")
            .Matches("[0-9]").WithMessage("At least one digit is required.")
            .Matches("[^a-zA-Z0-9]").WithMessage("At least one special character is required.");
    }
}

public class UpdateResidentRequestValidator : AbstractValidator<UpdateResidentRequest>
{
    public UpdateResidentRequestValidator(TimeProvider clock)
    {
        RuleFor(x => x.FullName).ValidFullName();
        RuleFor(x => x.DateOfBirth).ValidDateOfBirth(clock);
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Status).Must(s => s is null || ResidentStatusNames.IsValid(s))
            .WithMessage($"Status must be one of: {ResidentStatusNames.List}.");
    }
}

public class ApproveResidentRequestValidator : AbstractValidator<ApproveResidentRequest>
{
    public ApproveResidentRequestValidator() => RuleFor(x => x.ReviewNote).MaximumLength(1000);
}

public class RejectResidentRequestValidator : AbstractValidator<RejectResidentRequest>
{
    public RejectResidentRequestValidator() =>
        RuleFor(x => x.ReviewNote).NotEmpty().WithMessage("BR-08: A rejection reason is required.").MaximumLength(1000);
}

public class ResidentListQueryValidator : ListQueryValidator<ResidentListQuery>
{
    public ResidentListQueryValidator() : base(ResidentSorts.All) =>
        RuleFor(x => x.Status).Must(s => s is null || ResidentStatusNames.IsValid(s))
            .WithMessage($"Status must be one of: {ResidentStatusNames.List}.");
}

public static class ResidentSorts
{
    public const string FullName = "fullName", StudentCode = "studentCode", Email = "email", CreatedAt = "createdAt";
    public static readonly string[] All = [FullName, StudentCode, Email, CreatedAt];
}

/// <summary>So ten enum, khong dung Enum.TryParse vi no nhan ca so.</summary>
public static class ResidentStatusNames
{
    public static string List => string.Join(", ", Enum.GetNames<ResidentStatus>());

    public static bool IsValid(string value) =>
        Enum.GetNames<ResidentStatus>().Contains(value, StringComparer.OrdinalIgnoreCase);

    public static ResidentStatus Parse(string value) => Enum.Parse<ResidentStatus>(value, ignoreCase: true);
}

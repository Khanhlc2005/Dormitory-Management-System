using Dorm.Application.Modules.Housing.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Housing.Validators;

/// <summary>Trang thai hien thi/loc cua hop dong; Expired chi la gia tri tinh ra (BR-16).</summary>
public static class ContractStatusNames
{
    public const string Active = "Active", Terminated = "Terminated", Expired = "Expired";
    private static readonly string[] All = [Active, Terminated, Expired];

    public static string? Canonical(string value) =>
        All.FirstOrDefault(s => s.Equals(value, StringComparison.OrdinalIgnoreCase));
}

public static class ContractSorts
{
    public const string StartDate = "startDate", EndDate = "endDate", ResidentName = "residentName", CreatedAt = "createdAt";
    public static readonly string[] All = [StartDate, EndDate, ResidentName, CreatedAt];
}

public class ContractListQueryValidator : ListQueryValidator<ContractListQuery>
{
    public ContractListQueryValidator() : base(ContractSorts.All) =>
        RuleFor(x => x.Status).Must(s => s is null || ContractStatusNames.Canonical(s) is not null)
            .WithMessage("Status must be one of: Active, Terminated, Expired.");
}

public class CreateContractRequestValidator : AbstractValidator<CreateContractRequest>
{
    /// <summary>Gioi han nam de AddMonths khong tran va bat ngay bi bo trong (0001-01-01).</summary>
    private static readonly DateOnly MinDate = new(2000, 1, 1), MaxDate = new(2100, 12, 31);
    public const int MaxMonths = 12;

    public CreateContractRequestValidator()
    {
        RuleFor(x => x.ResidentId).GreaterThan(0);
        RuleFor(x => x.RoomId).GreaterThan(0);
        RuleFor(x => x.StartDate).InclusiveBetween(MinDate, MaxDate);
        RuleFor(x => x.EndDate).InclusiveBetween(MinDate, MaxDate);
        RuleFor(x => x.EndDate)
            .GreaterThan(x => x.StartDate).WithMessage("BR-13: endDate must be after startDate.")
            .Must((r, end) => end <= r.StartDate.AddMonths(MaxMonths))
            .WithMessage($"BR-13: A contract lasts at most {MaxMonths} months.")
            .When(x => x.StartDate >= MinDate && x.StartDate <= MaxDate);
    }
}

public class TerminateContractRequestValidator : AbstractValidator<TerminateContractRequest>
{
    public TerminateContractRequestValidator()
    {
        RuleFor(x => x.TerminatedAt).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("BR-15: A termination reason is required.").MaximumLength(1000);
    }
}

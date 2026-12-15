using Dorm.Application.Modules.Service.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Service.Validators;

public sealed class CreateRepairRequestValidator : AbstractValidator<CreateRepairRequest>
{
    public CreateRepairRequestValidator()
    {
        RuleFor(x => x.RoomId).GreaterThan(0).WithMessage("Invalid room.");
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Title is required.")
            .MaximumLength(100).WithMessage("Title must be at most 100 characters (BR-36).");
        RuleFor(x => x.Description)
            .NotNull().WithMessage("Description cannot be null.")
            .MaximumLength(1000).WithMessage("Description must be at most 1,000 characters (BR-36).");
    }
}

public sealed class AssignRepairRequestValidator : AbstractValidator<AssignRepairRequest>
{
    public AssignRepairRequestValidator()
    {
        RuleFor(x => x.StaffId).GreaterThan(0).WithMessage("Invalid maintenance staff member.");
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("Note must be at most 500 characters.");
    }
}

public sealed class ChangeRepairStatusRequestValidator : AbstractValidator<ChangeRepairStatusRequest>
{
    private static readonly HashSet<string> ValidActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Start", "Complete", "Reject", "Cancel"
    };

    public ChangeRepairStatusRequestValidator()
    {
        RuleFor(x => x.Action)
            .NotEmpty().WithMessage("Status action is required.")
            .Must(a => a is not null && ValidActions.Contains(a.Trim()))
            .WithMessage("Action must be one of: Start, Complete, Reject, Cancel.");
        RuleFor(x => x.Note).MaximumLength(1000).WithMessage("Note must be at most 1,000 characters.");
        RuleFor(x => x.ResolutionNote).MaximumLength(1000).WithMessage("Resolution note must be at most 1,000 characters.");
    }
}

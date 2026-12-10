using Dorm.Application.Modules.Service.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Service.Validators;

public sealed class CreateRepairRequestValidator : AbstractValidator<CreateRepairRequest>
{
    public CreateRepairRequestValidator()
    {
        RuleFor(x => x.RoomId).GreaterThan(0).WithMessage("Phòng không hợp lệ.");
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Tiêu đề là bắt buộc.")
            .MaximumLength(100).WithMessage("Tiêu đề tối đa 100 ký tự (BR-36).");
        RuleFor(x => x.Description)
            .NotNull().WithMessage("Mô tả không được null.")
            .MaximumLength(1000).WithMessage("Mô tả tối đa 1.000 ký tự (BR-36).");
    }
}

public sealed class AssignRepairRequestValidator : AbstractValidator<AssignRepairRequest>
{
    public AssignRepairRequestValidator()
    {
        RuleFor(x => x.StaffId).GreaterThan(0).WithMessage("Nhân viên bảo trì không hợp lệ.");
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("Ghi chú tối đa 500 ký tự.");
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
            .NotEmpty().WithMessage("Hành động chuyển trạng thái là bắt buộc.")
            .Must(a => a is not null && ValidActions.Contains(a.Trim()))
            .WithMessage("Action phải là một trong: Start, Complete, Reject, Cancel.");
        RuleFor(x => x.Note).MaximumLength(1000).WithMessage("Ghi chú tối đa 1.000 ký tự.");
        RuleFor(x => x.ResolutionNote).MaximumLength(1000).WithMessage("Ghi chú xử lý tối đa 1.000 ký tự.");
    }
}

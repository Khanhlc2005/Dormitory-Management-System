using Dorm.Application.Modules.Access.Dtos;
using FluentValidation;

namespace Dorm.Application.Modules.Access.Validators;

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

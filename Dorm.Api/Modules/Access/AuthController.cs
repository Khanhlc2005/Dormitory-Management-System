using Dorm.Application.Modules.Access.Dtos;
using Dorm.Application.Modules.Access.Services;
using Dorm.Application.Modules.Housing.Dtos;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Access;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController(IAuthService auth, IRegistrationService registration, IValidator<LoginRequest> loginValidator)
    : ControllerBase
{
    /// <summary>Resident tu dang ky: tao user + ho so Resident Pending (BR-07, BR-10).</summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResidentDto>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var resident = await registration.RegisterAsync(request, ct);
        return Created($"/api/residents/{resident.Id}", resident);
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var validation = await loginValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            foreach (var e in validation.Errors) ModelState.AddModelError(e.PropertyName, e.ErrorMessage);
            return ValidationProblem(ModelState);
        }

        var result = await auth.LoginAsync(request, ct);
        return result is null
            ? Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Email hoac mat khau khong dung.")
            : Ok(result);
    }
}

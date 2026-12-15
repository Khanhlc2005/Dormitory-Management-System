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
    [EndpointSummary("Register a resident account")]
    [EndpointDescription("Public. Creates the user (role Resident) and a Pending resident profile in one transaction (BR-07). StudentCode and Email are unique; phone has 10 digits starting with 0; age 16 or older (BR-10). Example: {\"studentCode\":\"SV001\",\"fullName\":\"Demo Student\",\"dateOfBirth\":\"2005-01-31\",\"phone\":\"0900000000\",\"email\":\"sv001@dorm.test\",\"password\":\"<password>\"} returns 201 with the profile, status Pending.")]
    [HttpPost("register")]
    [ProducesResponseType(typeof(ResidentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResidentDto>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var resident = await registration.RegisterAsync(request, ct);
        return Created($"/api/residents/{resident.Id}", resident);
    }

    [EndpointSummary("Log in and get a JWT")]
    [EndpointDescription("Public. Pending residents can log in but only see their own profile (BR-07). Example: {\"email\":\"admin@dorm.test\",\"password\":\"<password>\"} returns 200 {\"token\":\"<jwt>\",\"expiresAt\":\"...\",\"user\":{\"id\":1,\"fullName\":\"Demo Admin\",\"email\":\"admin@dorm.test\",\"role\":\"DormitoryAdmin\"}}.")]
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

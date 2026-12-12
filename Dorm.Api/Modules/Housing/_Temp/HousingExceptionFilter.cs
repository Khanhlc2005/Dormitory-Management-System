using Dorm.Application.Modules.Housing._Temp;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Dorm.Api.Modules.Housing._Temp;

// TODO(M3-shared): bo filter nay khi GlobalExceptionHandler cua Shared kit (PR #4) merge;
// handler do da doi ValidationException -> 400 va AppException(ruleCode) -> 409.
/// <summary>
/// Chi gan cho controller cua Housing: HousingException -> ProblemDetails (+ruleCode),
/// FluentValidation.ValidationException -> ValidationProblemDetails 400.
/// </summary>
public sealed class HousingExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        var instance = context.HttpContext.Request.Path.Value;
        switch (context.Exception)
        {
            case ValidationException ve:
                var errors = ve.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
                context.Result = Problem(new ValidationProblemDetails(errors)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Du lieu dau vao khong hop le.",
                    Instance = instance,
                });
                context.ExceptionHandled = true;
                break;

            case HousingException he:
                var pd = new ProblemDetails
                {
                    Status = he.StatusCode,
                    Title = he.StatusCode switch
                    {
                        StatusCodes.Status404NotFound => "Khong tim thay.",
                        StatusCodes.Status409Conflict => "Xung dot du lieu.",
                        _ => "Yeu cau khong hop le.",
                    },
                    Detail = he.Message,
                    Instance = instance,
                };
                if (he.RuleCode is not null) pd.Extensions["ruleCode"] = he.RuleCode;
                context.Result = Problem(pd);
                context.ExceptionHandled = true;
                break;
        }
    }

    private static ObjectResult Problem(ProblemDetails pd) => new(pd)
    {
        StatusCode = pd.Status,
        ContentTypes = { "application/problem+json" },
    };
}

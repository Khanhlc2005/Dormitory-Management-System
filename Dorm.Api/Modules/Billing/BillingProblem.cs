using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

// TODO(M3-shared): doi sang exception + GlobalExceptionHandler cua Shared kit khi PR #4 merge.
internal static class BillingProblem
{
    /// <summary>
    /// ProblemDetails theo docs/CRUD-PATTERN.md: title chung theo status, thong bao cu the o detail
    /// (bat dau bang ma rule neu co), extension "ruleCode" (vd "BR-19").
    /// </summary>
    public static IActionResult Create(ControllerBase controller, int status, string? message, string? ruleCode)
    {
        var title = status switch
        {
            StatusCodes.Status403Forbidden => "Khong co quyen.",
            StatusCodes.Status404NotFound => "Khong tim thay.",
            StatusCodes.Status409Conflict => "Xung dot du lieu.",
            _ => "Yeu cau khong hop le.",
        };
        var detail = ruleCode is not null && message is not null && !message.Contains(ruleCode)
            ? $"{ruleCode}: {message}"
            : message;
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(controller.HttpContext, status, title, detail: detail);
        if (ruleCode is not null) problem.Extensions["ruleCode"] = ruleCode;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}

using Microsoft.AspNetCore.Mvc;

namespace Dorm.Api.Modules.Billing;

internal static class BillingProblem
{
    /// <summary>ProblemDetails kem extension "ruleCode" (vd "BR-19") theo quy uoc API trong AGENTS.md.</summary>
    public static IActionResult Create(ControllerBase controller, int status, string? title, string? ruleCode)
    {
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(controller.HttpContext, status, title);
        if (ruleCode is not null) problem.Extensions["ruleCode"] = ruleCode;
        return new ObjectResult(problem) { StatusCode = status };
    }
}

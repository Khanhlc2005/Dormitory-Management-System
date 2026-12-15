using Dorm.Application.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Api.Common;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, problem) = MapException(exception, httpContext);

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogWarning("Handled {ExceptionType} ({Status}) on {Method} {Path}: {Message}",
                exception.GetType().Name, status, httpContext.Request.Method, httpContext.Request.Path, exception.Message);
        }

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }

    private static (int Status, ProblemDetails Problem) MapException(Exception exception, HttpContext ctx)
    {
        var instance = ctx.Request.Path.Value;

        if (exception is ValidationException fv)
        {
            var errors = fv.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

            var vpd = new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation Failed",
                Detail = "One or more validation errors occurred.",
                Instance = instance,
            };
            return (StatusCodes.Status400BadRequest, vpd);
        }

        if (exception is AppException appEx)
        {
            ProblemDetails pd = appEx.Errors is not null
                ? new ValidationProblemDetails(appEx.Errors)
                {
                    Status = appEx.StatusCode,
                    Title = appEx.Title,
                    Detail = appEx.Message,
                    Instance = instance,
                }
                : new ProblemDetails
                {
                    Status = appEx.StatusCode,
                    Title = appEx.Title,
                    Detail = appEx.Message,
                    Instance = instance,
                };

            if (!string.IsNullOrWhiteSpace(appEx.RuleCode))
            {
                pd.Extensions["ruleCode"] = appEx.RuleCode;
            }

            return (appEx.StatusCode, pd);
        }

        if (exception is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } })
        {
            return (StatusCodes.Status409Conflict, new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Detail = "A duplicate record already exists (unique constraint violated).",
                Instance = instance,
            });
        }

        if (exception is UnauthorizedAccessException)
        {
            return (StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = "You do not have permission to perform this action.",
                Instance = instance,
            });
        }

        if (exception is KeyNotFoundException)
        {
            return (StatusCodes.Status404NotFound, new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = "The requested record was not found.",
                Instance = instance,
            });
        }

        return (StatusCodes.Status500InternalServerError, new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Internal Server Error",
            Detail = "An unexpected server error occurred.",
            Instance = instance,
        });
    }
}

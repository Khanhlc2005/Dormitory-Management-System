namespace Dorm.Application.Common;

public abstract class AppException(
    int statusCode,
    string title,
    string message,
    string? ruleCode = null,
    IDictionary<string, string[]>? errors = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
    public string? RuleCode { get; } = ruleCode;
    public IDictionary<string, string[]>? Errors { get; } = errors;
}

public sealed class BadRequestException(string message, IDictionary<string, string[]>? errors = null)
    : AppException(400, "Bad Request", message, errors: errors);

public sealed class UnauthorizedException(string message = "Not authenticated or invalid token.")
    : AppException(401, "Unauthorized", message);

public sealed class ForbiddenException(string message = "You do not have permission to perform this action.")
    : AppException(403, "Forbidden", message);

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message) : base(404, "Not Found", message) { }

    public NotFoundException(string entityName, object id)
        : base(404, "Not Found", $"{entityName} ({id}) was not found.") { }
}

public sealed class BusinessRuleException(string ruleCode, string message)
    : AppException(409, "Business Rule Violation", $"{ruleCode}: {message}", ruleCode: ruleCode);

public sealed class ConflictException(string message, string? ruleCode = null)
    : AppException(409, "Conflict", message, ruleCode: ruleCode);

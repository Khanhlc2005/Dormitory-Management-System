namespace Dorm.Application.Modules.Billing.Services;

/// <summary>
/// Ket qua nghiep vu: Value khi thanh cong, hoac StatusCode + Title (+ RuleCode, vd "BR-19") de controller tra ProblemDetails.
/// RuleCode duoc dua vao extension "ruleCode" (AGENTS.md, quy uoc API).
/// </summary>
public record BillingResult<T>(T? Value, int? StatusCode = null, string? Title = null, string? RuleCode = null)
{
    public bool IsSuccess => StatusCode is null;
    public static BillingResult<T> Ok(T value) => new(value);
    public static BillingResult<T> NotFound(string title) => new(default, 404, title);
    public static BillingResult<T> Forbidden(string title) => new(default, 403, title);
    public static BillingResult<T> Conflict(string title, string? ruleCode = null) => new(default, 409, title, ruleCode);
    public static BillingResult<T> BadRequest(string title, string? ruleCode = null) => new(default, 400, title, ruleCode);
}

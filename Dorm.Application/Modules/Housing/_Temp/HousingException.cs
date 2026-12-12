namespace Dorm.Application.Modules.Housing._Temp;

// TODO(M3-shared): thay bang AppException/BusinessRuleException cua Shared kit khi M3 merge (PR #4).
/// <summary>
/// Loi nghiep vu cua module Housing. Filter <c>HousingExceptionFilter</c> (Dorm.Api) doi thanh ProblemDetails;
/// 409 kem extension <c>ruleCode</c> (vd "BR-01").
/// </summary>
public class HousingException(int statusCode, string message, string? ruleCode = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string? RuleCode { get; } = ruleCode;

    public static HousingException NotFound(string message) => new(404, message);

    /// <summary>Vi pham business rule -> 409; message nen bat dau bang ma rule.</summary>
    public static HousingException Rule(string ruleCode, string message) => new(409, $"{ruleCode}: {message}", ruleCode);

    /// <summary>Trung ban ghi / du lieu dang duoc tham chieu -> 409 khong co ruleCode.</summary>
    public static HousingException Conflict(string message) => new(409, message);
}

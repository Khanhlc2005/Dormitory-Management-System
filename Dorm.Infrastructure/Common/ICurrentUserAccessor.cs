namespace Dorm.Infrastructure.Common;

/// <summary>
/// Cung cap thong tin nguoi dung hien tai va ten thao tac nghiep vu cho AuditSaveChangesInterceptor.
/// An toan khi khong co HttpContext (seed data, background job, unit test).
/// </summary>
public interface ICurrentUserAccessor
{
    int? UserId { get; }
    string? IpAddress { get; }
    string? CurrentAction { get; }
    IDisposable BeginAction(string actionName);
}

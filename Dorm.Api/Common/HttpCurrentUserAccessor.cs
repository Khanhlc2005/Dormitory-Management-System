using Dorm.Infrastructure.Common;

namespace Dorm.Api.Common;

public sealed class HttpCurrentUserAccessor(IHttpContextAccessor httpContextAccessor) : ICurrentUserAccessor
{
    private static readonly AsyncLocal<string?> ActionContext = new();

    public int? UserId
    {
        get
        {
            var sub = httpContextAccessor.HttpContext?.User?.FindFirst("sub")?.Value;
            return int.TryParse(sub, out var id) ? id : null;
        }
    }

    public string? IpAddress =>
        httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString();

    public string? CurrentAction => ActionContext.Value;

    public IDisposable BeginAction(string actionName)
    {
        var previous = ActionContext.Value;
        ActionContext.Value = actionName;
        return new ActionScope(previous);
    }

    private sealed class ActionScope(string? previous) : IDisposable
    {
        public void Dispose() => ActionContext.Value = previous;
    }
}

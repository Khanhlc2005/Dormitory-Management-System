namespace Dorm.Application.Modules.Billing.Services;

// TODO(M3-shared): doi sang VietnamTime.EscapeLike cua Shared kit khi PR #4 merge.
/// <summary>Escape ky tu dai dien cua LIKE/ILIKE (\, %, _) trong tu khoa tim kiem.</summary>
public static class LikeText
{
    public const string EscapeChar = "\\";

    public static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}

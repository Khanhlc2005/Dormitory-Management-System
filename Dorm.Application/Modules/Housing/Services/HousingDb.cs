using System.Linq.Expressions;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Application.Modules.Housing.Validators;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>Tien ich chung cua cac service Building/Room/Contract.</summary>
internal static class HousingDb
{
    /// <summary>Sap xep theo cot da qua whitelist, luon ThenBy(Id) de phan trang on dinh.</summary>
    public static IQueryable<T> SortBy<T, TKey>(this IQueryable<T> q, Expression<Func<T, TKey>> key, bool desc)
        where T : BaseEntity =>
        (desc ? q.OrderByDescending(key) : q.OrderBy(key)).ThenBy(x => x.Id);

    public const string LikeEscapeCharacter = "\\";

    /// <summary>
    /// Builds a "contains" pattern for ILike in which the user's %, _ and \ are matched literally.
    /// Pass <see cref="LikeEscapeCharacter"/> to ILike as well.
    /// </summary>
    // TODO(M3-shared): replace with VietnamTime.EscapeLike from the Shared kit once PR #4 is merged.
    public static string ContainsPattern(string term) =>
        $"%{term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";

    public static bool IsDesc(QueryParams query) =>
        string.Equals(query.Order, "desc", StringComparison.OrdinalIgnoreCase);

    public static async Task<PagedResult<TDto>> ToPagedAsync<T, TDto>(
        this IQueryable<T> q, QueryParams query, Expression<Func<T, TDto>> map, CancellationToken ct)
    {
        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(map).ToListAsync(ct);
        return new PagedResult<TDto>(items, query.Page, query.PageSize, total);
    }

    /// <summary>
    /// Khoa dong (SELECT ... FOR UPDATE) trong transaction dang mo. Dung cho Room (D-99: tao hop dong
    /// va giam Capacity cung luc, BR-14) va noi that (D-100).
    /// </summary>
    public static Task LockRoomAsync(this AppDbContext db, int roomId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Rooms\" WHERE \"Id\" = {roomId} FOR UPDATE", ct);

    /// <summary>
    /// Tao hop dong khoa FOR SHARE dong Room va Building: PUT/DELETE vo hieu hoa (FOR UPDATE) phai cho nhau
    /// (BR-05), con hai hop dong khac giuong trong cung phong van chay song song.
    /// </summary>
    public static Task ShareLockRoomAndBuildingAsync(this AppDbContext db, int roomId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"Rooms\" r JOIN \"Buildings\" b ON b.\"Id\" = r.\"BuildingId\" WHERE r.\"Id\" = {roomId} FOR SHARE", ct);

    public static Task LockBuildingAsync(this AppDbContext db, int buildingId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Buildings\" WHERE \"Id\" = {buildingId} FOR UPDATE", ct);

    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>Bang cua module khac (vd UtilityReading.RoomId) dang tro toi dong bi xoa.</summary>
    public static bool IsForeignKeyViolation(Exception ex) =>
        (ex as PostgresException ?? ex.InnerException as PostgresException)
            is { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation };

    /// <summary>Duyet, tu choi, chuyen Inactive; tao hop dong khoa Room truoc, Resident sau (D-99).</summary>
    public static Task LockResidentAsync(this AppDbContext db, int residentId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Residents\" WHERE \"Id\" = {residentId} FOR UPDATE", ct);

    /// <summary>
    /// D-102: loc danh sach theo trang thai. <c>isActive</c> cu (neu co) thang <c>status</c>; mac dinh chi Active;
    /// <c>All</c> khong loc. Gia tri da qua validator (<see cref="ActiveFilter"/>).
    /// </summary>
    public static IQueryable<T> ByActivity<T>(this IQueryable<T> q, bool? isActive, string? status,
        System.Linq.Expressions.Expression<Func<T, bool>> isActiveOf, System.Linq.Expressions.Expression<Func<T, bool>> isInactiveOf)
    {
        if (isActive is { } flag) return q.Where(flag ? isActiveOf : isInactiveOf);
        return ActiveFilter.Canonical(status) switch
        {
            ActiveFilter.All => q,
            ActiveFilter.Inactive => q.Where(isInactiveOf),
            _ => q.Where(isActiveOf),
        };
    }

    public static async Task SaveOrConflictAsync(this AppDbContext db, string duplicateMessage, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Unique index bat truong hop hai request tao trung cung luc (sau buoc kiem tra truoc).
            throw HousingException.Conflict(duplicateMessage);
        }
    }
}

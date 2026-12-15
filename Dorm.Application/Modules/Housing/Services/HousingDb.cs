using System.Linq.Expressions;
using Dorm.Application.Common;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Housing.Services;

/// <summary>Tien ich chung cua 3 service Building/Room/Bed.</summary>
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
    /// Khoa dong (SELECT ... FOR UPDATE) trong transaction dang mo. Dung cho Room (BR-01/BR-02: them giuong
    /// va giam Capacity cung luc) va Bed (BR-04; Phase 06 tao hop dong cung khoa dong Bed, BR-14).
    /// </summary>
    public static Task LockRoomAsync(this AppDbContext db, int roomId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Rooms\" WHERE \"Id\" = {roomId} FOR UPDATE", ct);

    public static Task LockBedAsync(this AppDbContext db, int bedId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Beds\" WHERE \"Id\" = {bedId} FOR UPDATE", ct);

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
    public static bool IsForeignKeyViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation };

    /// <summary>Duyet, tu choi, chuyen Inactive; Phase 06 tao hop dong khoa Bed truoc, Resident sau.</summary>
    public static Task LockResidentAsync(this AppDbContext db, int residentId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Residents\" WHERE \"Id\" = {residentId} FOR UPDATE", ct);

    /// <summary>
    /// Quy uoc xoa (D-05): thu xoa cung; neu bang khac van tham chieu (FK) thi chuyen sang vo hieu hoa.
    /// </summary>
    public static async Task HardDeleteOrDeactivateAsync<T>(this AppDbContext db, T entity, Action<T> deactivate, CancellationToken ct)
        where T : class
    {
        db.Remove(entity);
        try
        {
            await db.SaveChangesAsync(ct);
            return;
        }
        catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
        {
            db.Entry(entity).State = EntityState.Unchanged;
        }
        deactivate(entity);
        await db.SaveChangesAsync(ct);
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

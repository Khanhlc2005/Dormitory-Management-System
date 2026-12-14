using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Application.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Billing.Services;

public interface IReadingService
{
    Task<PagedResult<ReadingDto>> ListAsync(ReadingListQuery query, CancellationToken ct = default);
    Task<ReadingDto?> GetAsync(int id, CancellationToken ct = default);
    Task<BillingResult<ReadingDto>> CreateAsync(CreateReadingRequest request, int readerId, CancellationToken ct = default);
    Task<BillingResult<ReadingDto>> UpdateAsync(int id, UpdateReadingRequest request, int readerId, CancellationToken ct = default);
}

/// <summary>UC09 - Ghi chi so dien/nuoc thu cong. BR-18 -> BR-24.</summary>
public class ReadingService(AppDbContext db, TimeProvider clock) : IReadingService
{
    /// <summary>BR-22: ngay ghi toi da 5 ngay dau cua thang M+1.</summary>
    public const int ReadingGraceDays = 5;

    public async Task<PagedResult<ReadingDto>> ListAsync(ReadingListQuery query, CancellationToken ct = default)
    {
        var q = db.UtilityReadings.AsNoTracking().AsQueryable();
        if (query.RoomId is { } roomId) q = q.Where(r => r.RoomId == roomId);
        if (query.BuildingId is { } buildingId) q = q.Where(r => r.Room.BuildingId == buildingId);
        if (MonthText.TryParse(query.Month, out var month)) q = q.Where(r => r.Month == month);
        if (UtilityTypeNames.IsValid(query.UtilityType))
        {
            var type = UtilityTypeNames.Parse(query.UtilityType!);
            q = q.Where(r => r.UtilityType == type);
        }
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            // Escape % va _ de tu khoa tim kiem khong thanh ky tu dai dien
            var pattern = $"%{VietnamTime.EscapeLike(search)}%";
            q = q.Where(r => EF.Functions.ILike(r.Room.RoomNumber, pattern, "\\")
                          || EF.Functions.ILike(r.Room.Building.Code, pattern, "\\"));
        }

        var desc = string.Equals(query.Order, "desc", StringComparison.OrdinalIgnoreCase);
        // Sort/order/page da qua ReadingListQueryValidator (whitelist, sai -> 400). ThenBy(Id) de phan trang on dinh (D-35)
        q = query.Sort?.ToLowerInvariant() switch
        {
            "room" => (desc ? q.OrderByDescending(r => r.Room.Building.Code).ThenByDescending(r => r.Room.RoomNumber)
                            : q.OrderBy(r => r.Room.Building.Code).ThenBy(r => r.Room.RoomNumber)).ThenBy(r => r.Id),
            "consumption" => (desc ? q.OrderByDescending(r => r.Consumption) : q.OrderBy(r => r.Consumption)).ThenBy(r => r.Id),
            "readingdate" => (desc ? q.OrderByDescending(r => r.ReadingDate) : q.OrderBy(r => r.ReadingDate)).ThenBy(r => r.Id),
            // Mac dinh: thang moi nhat truoc
            _ => (desc || query.Sort is null ? q.OrderByDescending(r => r.Month) : q.OrderBy(r => r.Month))
                .ThenBy(r => r.RoomId).ThenBy(r => r.UtilityType).ThenBy(r => r.Id),
        };

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await q.CountAsync(ct);
        var rows = await WithDetails(q).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var locked = await LockedKeysAsync(rows, ct);
        return new PagedResult<ReadingDto>(
            rows.Select(r => ToDto(r, locked.Contains((r.RoomId, r.Month)))).ToList(), page, pageSize, total);
    }

    public async Task<ReadingDto?> GetAsync(int id, CancellationToken ct = default)
    {
        var r = await WithDetails(db.UtilityReadings.AsNoTracking()).FirstOrDefaultAsync(x => x.Id == id, ct);
        return r is null ? null : ToDto(r, await IsLockedAsync(r.RoomId, r.Month, ct));
    }

    public Task<BillingResult<ReadingDto>> CreateAsync(CreateReadingRequest request, int readerId, CancellationToken ct = default) =>
        CreateCoreAsync(request, readerId, ReadingSource.Manual, ct);

    /// <summary>Dung chung cho UC09 (Manual) va UC10 (XmlImport): cung BR-18..24.</summary>
    internal async Task<BillingResult<ReadingDto>> CreateCoreAsync(CreateReadingRequest request, int readerId, ReadingSource source, CancellationToken ct)
    {
        MonthText.TryParse(request.Month, out var month); // validator da kiem dinh dang
        var type = UtilityTypeNames.Parse(request.UtilityType);

        // BR-19: khong cho thang o tuong lai
        var thisMonth = FirstOfMonth(Today());
        if (month > thisMonth)
            return Bad($"Month cannot be after the current month ({MonthText.Format(thisMonth)}).", "BR-19");

        // BR-22: ngay ghi trong thang M hoac toi da 5 ngay dau thang M+1
        if (DateWindowError(month, request.ReadingDate, Today()) is { } dateError) return Bad(dateError, "BR-22");

        // BR-24: phong (va toa) dang hoat dong
        var room = await db.Rooms.AsNoTracking().Include(r => r.Building).FirstOrDefaultAsync(r => r.Id == request.RoomId, ct);
        if (room is null) return BillingResult<ReadingDto>.NotFound("Room not found.");
        if (!room.IsActive || !room.Building.IsActive)
            return Conflict("The room or building is inactive, so readings cannot be recorded (BR-24).", "BR-24");

        // BR-22: nguoi ghi la user dang hoat dong, role MaintenanceStaff hoac DormitoryAdmin
        if (!await IsValidReaderAsync(readerId, ct))
            return Conflict("The reader must be an active MaintenanceStaff or DormitoryAdmin (BR-22).", "BR-22");

        // BR-23: phong/thang da co hoa don chua huy thi khong ghi them chi so
        if (await IsLockedAsync(room.Id, month, ct))
            return Conflict("The room already has an active invoice for this month, so no more readings can be recorded (BR-23).", "BR-23");

        // BR-19: moi (Room, Month, UtilityType) chi 1 reading
        if (await db.UtilityReadings.AnyAsync(r => r.RoomId == room.Id && r.Month == month && r.UtilityType == type, ct))
            return Conflict($"The room already has a {type} reading for {MonthText.Format(month)} (BR-19).", "BR-19");

        // BR-21: Previous = Current cua reading gan nhat truoc do; khong cho chen thang cu hon reading moi nhat
        var latest = await db.UtilityReadings.AsNoTracking()
            .Where(r => r.RoomId == room.Id && r.UtilityType == type)
            .OrderByDescending(r => r.Month).FirstOrDefaultAsync(ct);
        decimal previous;
        if (latest is null)
        {
            if (request.PreviousReading is not { } first)
                return Bad("First reading of the room: PreviousReading (opening value) is required (BR-21).", "BR-21");
            previous = first;
        }
        else
        {
            if (latest.Month > month)
                return Conflict($"A reading for {MonthText.Format(latest.Month)} already exists; earlier months cannot be added (BR-21).", "BR-21");
            if (request.PreviousReading is { } given && given != latest.CurrentReading)
                return Bad($"PreviousReading must equal the current value of {MonthText.Format(latest.Month)} ({latest.CurrentReading}) (BR-21).", "BR-21");
            previous = latest.CurrentReading;
        }

        // BR-20
        if (request.CurrentReading < previous)
            return Bad($"CurrentReading ({request.CurrentReading}) must be >= PreviousReading ({previous}) (BR-20).", "BR-20");

        // BR-18: tariff cung loai, co hieu luc vao ngay 1 cua thang M (D-40)
        var tariff = await db.Tariffs.AsNoTracking()
            .Where(t => t.UtilityType == type && t.EffectiveFrom <= month && (t.EffectiveTo == null || t.EffectiveTo >= month))
            .OrderByDescending(t => t.EffectiveFrom).FirstOrDefaultAsync(ct);
        if (tariff is null)
            return Conflict($"No {type} tariff in effect on {month:yyyy-MM-dd} (BR-18).", "BR-18");

        var reading = new UtilityReading
        {
            RoomId = room.Id, Month = month, UtilityType = type,
            PreviousReading = previous, CurrentReading = request.CurrentReading,
            TariffId = tariff.Id, ReaderId = readerId, ReadingDate = request.ReadingDate,
            Source = source,
        };
        db.UtilityReadings.Add(reading);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // 2 request cung luc cho cung (Room, Month, UtilityType)
            return Conflict($"The room already has a {type} reading for {MonthText.Format(month)} (BR-19).", "BR-19");
        }
        return BillingResult<ReadingDto>.Ok((await GetAsync(reading.Id, ct))!);
    }

    public async Task<BillingResult<ReadingDto>> UpdateAsync(int id, UpdateReadingRequest request, int readerId, CancellationToken ct = default)
    {
        var reading = await db.UtilityReadings.Include(r => r.Room).ThenInclude(r => r.Building)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
        if (reading is null) return BillingResult<ReadingDto>.NotFound("Reading not found.");

        if (DateWindowError(reading.Month, request.ReadingDate, Today()) is { } dateError) return Bad(dateError, "BR-22");
        if (!reading.Room.IsActive || !reading.Room.Building.IsActive)
            return Conflict("The room or building is inactive, so readings cannot be edited (BR-24).", "BR-24");
        if (!await IsValidReaderAsync(readerId, ct))
            return Conflict("The reader must be an active MaintenanceStaff or DormitoryAdmin (BR-22).", "BR-22");

        // BR-23: khoa khi phong/thang da co hoa don chua huy
        if (await IsLockedAsync(reading.RoomId, reading.Month, ct))
            return Conflict("The room has an active invoice for this month; cancel the invoice before editing the reading (BR-23).", "BR-23");

        // BR-21: thang sau da lay CurrentReading nay lam Previous -> khong sua de giu chuoi chi so lien mach
        if (await db.UtilityReadings.AnyAsync(r => r.RoomId == reading.RoomId && r.UtilityType == reading.UtilityType && r.Month > reading.Month, ct))
            return Conflict("A reading for a later month exists, so this reading cannot be edited (BR-21).", "BR-21");

        // BR-20
        if (request.CurrentReading < reading.PreviousReading)
            return Bad($"CurrentReading ({request.CurrentReading}) must be >= PreviousReading ({reading.PreviousReading}) (BR-20).", "BR-20");

        reading.CurrentReading = request.CurrentReading;
        reading.ReadingDate = request.ReadingDate;
        // ReaderId giu nguoi ghi ban dau (D-61); lich su sua do AuditLog ghi
        await db.SaveChangesAsync(ct);
        return BillingResult<ReadingDto>.Ok((await GetAsync(reading.Id, ct))!);
    }

    private static IQueryable<UtilityReading> WithDetails(IQueryable<UtilityReading> q) =>
        q.Include(r => r.Room).ThenInclude(r => r.Building).Include(r => r.Tariff).Include(r => r.Reader);

    private async Task<bool> IsValidReaderAsync(int userId, CancellationToken ct) =>
        await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct)
        && await (from ur in db.UserRoles
                  join role in db.Roles on ur.RoleId equals role.Id
                  where ur.UserId == userId && (role.Name == Roles.MaintenanceStaff || role.Name == Roles.DormitoryAdmin)
                  select ur).AnyAsync(ct);

    /// <summary>BR-23: phong/thang co hoa don chua huy.</summary>
    private Task<bool> IsLockedAsync(int roomId, DateOnly month, CancellationToken ct) =>
        db.Invoices.AnyAsync(i => i.RoomId == roomId && i.Month == month && i.Status != InvoiceStatus.Cancelled, ct);

    private async Task<HashSet<(int, DateOnly)>> LockedKeysAsync(List<UtilityReading> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var roomIds = rows.Select(r => r.RoomId).Distinct().ToList();
        var months = rows.Select(r => r.Month).Distinct().ToList();
        var keys = await db.Invoices.AsNoTracking()
            .Where(i => roomIds.Contains(i.RoomId) && months.Contains(i.Month) && i.Status != InvoiceStatus.Cancelled)
            .Select(i => new { i.RoomId, i.Month }).Distinct().ToListAsync(ct);
        return keys.Select(k => (k.RoomId, k.Month)).ToHashSet();
    }

    /// <summary>BR-22: ReadingDate trong [ngay 1 thang M, ngay 5 thang M+1] va khong sau hom nay (gio VN).</summary>
    private static string? DateWindowError(DateOnly month, DateOnly readingDate, DateOnly today)
    {
        if (readingDate > today)
            return $"ReadingDate cannot be after today ({today:yyyy-MM-dd}) (BR-22).";
        var last = month.AddMonths(1).AddDays(ReadingGraceDays - 1);
        return readingDate < month || readingDate > last
            ? $"ReadingDate must be from {month:yyyy-MM-dd} to {last:yyyy-MM-dd} (BR-22)."
            : null;
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private DateOnly Today() => VietnamTime.Today(clock);

    private static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);

    private static BillingResult<ReadingDto> Bad(string title, string rule) => BillingResult<ReadingDto>.BadRequest(title, rule);
    private static BillingResult<ReadingDto> Conflict(string title, string rule) => BillingResult<ReadingDto>.Conflict(title, rule);

    private static ReadingDto ToDto(UtilityReading r, bool locked) => new(
        r.Id, r.RoomId, r.Room.RoomNumber, r.Room.BuildingId, r.Room.Building.Code,
        MonthText.Format(r.Month), r.UtilityType.ToString(), r.PreviousReading, r.CurrentReading, r.Consumption,
        r.TariffId, r.Tariff.Code, r.Tariff.UnitPrice, r.ReaderId, r.Reader.FullName,
        r.ReadingDate, r.Source.ToString(), locked);
}

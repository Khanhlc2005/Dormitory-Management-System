using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Application.Modules.Housing._Temp;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Billing.Services;

/// <summary>Ket qua nghiep vu: Value khi thanh cong, hoac StatusCode + Title de controller tra ProblemDetails.</summary>
public record BillingResult<T>(T? Value, int? StatusCode = null, string? Title = null)
{
    public bool IsSuccess => StatusCode is null;
    public static BillingResult<T> Ok(T value) => new(value);
    public static BillingResult<T> NotFound(string title) => new(default, 404, title);
    public static BillingResult<T> Conflict(string title) => new(default, 409, title);
    public static BillingResult<T> BadRequest(string title) => new(default, 400, title);
}

public interface ITariffService
{
    Task<PagedResult<TariffDto>> ListAsync(TariffListQuery query, CancellationToken ct = default);
    Task<TariffDto?> GetAsync(int id, CancellationToken ct = default);
    Task<BillingResult<TariffDto>> CreateAsync(CreateTariffRequest request, CancellationToken ct = default);
    Task<BillingResult<TariffDto>> UpdateAsync(int id, UpdateTariffRequest request, CancellationToken ct = default);
}

public class TariffService(AppDbContext db, TimeProvider clock) : ITariffService
{
    private static readonly TimeZoneInfo VnTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");

    public async Task<PagedResult<TariffDto>> ListAsync(TariffListQuery query, CancellationToken ct = default)
    {
        var q = db.Tariffs.AsNoTracking().AsQueryable();
        // Controller da tra 400 neu UtilityType sai; o day chi loc khi hop le.
        if (UtilityTypeNames.IsValid(query.UtilityType))
        {
            var type = UtilityTypeNames.Parse(query.UtilityType!);
            q = q.Where(t => t.UtilityType == type);
        }
        if (query.CurrentOnly == true)
            q = q.Where(t => t.EffectiveTo == null);
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
            q = q.Where(t => EF.Functions.ILike(t.Code, $"%{search}%"));

        var desc = string.Equals(query.Order, "desc", StringComparison.OrdinalIgnoreCase);
        q = query.Sort?.ToLowerInvariant() switch
        {
            // ThenBy(Id) de thu tu on dinh khi trung gia tri -> phan trang khong lap/sot dong
            "code" => (desc ? q.OrderByDescending(t => t.Code) : q.OrderBy(t => t.Code)).ThenBy(t => t.Id),
            "unitprice" => (desc ? q.OrderByDescending(t => t.UnitPrice) : q.OrderBy(t => t.UnitPrice)).ThenBy(t => t.Id),
            // Mac dinh: moi nhat len dau
            _ => desc || query.Sort is null
                ? q.OrderByDescending(t => t.EffectiveFrom).ThenBy(t => t.UtilityType).ThenBy(t => t.Id)
                : q.OrderBy(t => t.EffectiveFrom).ThenBy(t => t.UtilityType).ThenBy(t => t.Id),
        };

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await q.CountAsync(ct);
        // Loc + phan trang ngay trong SQL; chi map DTO cho dung 1 trang
        var rows = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<TariffDto>(rows.Select(ToDto).ToList(), page, pageSize, total);
    }

    public async Task<TariffDto?> GetAsync(int id, CancellationToken ct = default)
    {
        var t = await db.Tariffs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return t is null ? null : ToDto(t);
    }

    public async Task<BillingResult<TariffDto>> CreateAsync(CreateTariffRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim();
        var type = UtilityTypeNames.Parse(request.UtilityType);

        // D-31: khong cho tariff moi hieu luc tu qua khu (tranh dong bieu gia cu hoi to).
        var today = Today();
        if (request.EffectiveFrom < today)
            return BillingResult<TariffDto>.BadRequest($"EffectiveFrom khong duoc truoc hom nay ({today:yyyy-MM-dd}).");

        if (await db.Tariffs.AnyAsync(t => t.Code == code, ct))
            return BillingResult<TariffDto>.Conflict("Ma tariff da ton tai.");

        var current = await db.Tariffs.FirstOrDefaultAsync(t => t.UtilityType == type && t.EffectiveTo == null, ct);
        if (current is not null)
        {
            if (request.EffectiveFrom <= current.EffectiveFrom)
                return BillingResult<TariffDto>.BadRequest(
                    $"EffectiveFrom phai sau {current.EffectiveFrom:yyyy-MM-dd} (ngay bat dau cua tariff hien hanh {current.Code}).");
            current.EffectiveTo = request.EffectiveFrom.AddDays(-1);
        }

        var tariff = new Tariff
        {
            Code = code, UtilityType = type, UnitPrice = request.UnitPrice,
            EffectiveFrom = request.EffectiveFrom, EffectiveTo = null,
        };
        db.Tariffs.Add(tariff);

        // 1 lan SaveChanges: dong tariff cu va tao tariff moi cung thanh cong hoac cung that bai.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Unique index (Code, tariff hien hanh moi loai) bat truong hop 2 request tao cung luc.
            return BillingResult<TariffDto>.Conflict("Tariff vua bi nguoi khac thay doi. Hay tai lai danh sach.");
        }
        return BillingResult<TariffDto>.Ok(ToDto(tariff));
    }

    public async Task<BillingResult<TariffDto>> UpdateAsync(int id, UpdateTariffRequest request, CancellationToken ct = default)
    {
        var tariff = await db.Tariffs.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (tariff is null) return BillingResult<TariffDto>.NotFound("Khong tim thay tariff.");

        var code = request.Code.Trim();
        if (await db.Tariffs.AnyAsync(t => t.Code == code && t.Id != id, ct))
            return BillingResult<TariffDto>.Conflict("Ma tariff da ton tai.");

        if (request.UnitPrice != tariff.UnitPrice && await IsUsedAsync(id, ct))
            return BillingResult<TariffDto>.Conflict(
                "Tariff da duoc dung cho chi so, khong duoc sua don gia. Hay tao tariff moi (BR-18).");

        tariff.Code = code;
        tariff.UnitPrice = request.UnitPrice;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return BillingResult<TariffDto>.Conflict("Tariff vua bi nguoi khac thay doi. Hay tai lai danh sach.");
        }
        return BillingResult<TariffDto>.Ok(ToDto(tariff));
    }

    /// <summary>BR-18: tariff da gan vao UtilityReading thi coi la da dung.</summary>
    // TODO(UC09): doi thanh db.UtilityReadings.AnyAsync(r => r.TariffId == tariffId, ct) khi co bang UtilityReading.
    private static Task<bool> IsUsedAsync(int tariffId, CancellationToken ct) => Task.FromResult(false);

    /// <summary>Chi loi unique (23505) moi la "trung/vua bi thay doi" -> 409. Loi khac (check constraint, ket noi) nem tiep -> 500.</summary>
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>Ngay hien tai theo gio Viet Nam.</summary>
    private DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), VnTimeZone).DateTime);

    private static TariffDto ToDto(Tariff t) =>
        new(t.Id, t.Code, t.UtilityType.ToString(), t.UnitPrice, t.EffectiveFrom, t.EffectiveTo, t.EffectiveTo == null);
}

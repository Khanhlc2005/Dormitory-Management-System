using Dorm.Application.Common;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Billing.Services;

/// <summary>Xem hoa don (Resident chi thay cua minh) va UC13 huy hoa don.</summary>
public partial class InvoiceService
{
    public async Task<PagedResult<InvoiceDto>> ListAsync(InvoiceListQuery query, InvoiceViewer viewer, CancellationToken ct = default)
    {
        var today = VietnamTime.Today(clock);
        var q = await ScopeAsync(viewer, ct);
        if (MonthText.TryParse(query.Month, out var month)) q = q.Where(i => i.Month == month);
        if (Enum.TryParse<InvoiceStatus>(query.Status, out var status) && Enum.IsDefined(status)) q = q.Where(i => i.Status == status);
        if (query.BuildingId is { } buildingId) q = q.Where(i => i.Room.BuildingId == buildingId);
        if (query.Overdue is { } overdue)
        {
            var expr = IsOverdueExpr(today);
            q = q.Where(overdue ? expr : System.Linq.Expressions.Expression.Lambda<Func<Invoice, bool>>(
                System.Linq.Expressions.Expression.Not(expr.Body), expr.Parameters));
        }
        var search = query.Search?.Trim();
        if (!string.IsNullOrEmpty(search))
        {
            var pattern = $"%{VietnamTime.EscapeLike(search)}%";
            q = q.Where(i => EF.Functions.ILike(i.InvoiceNo, pattern, "\\") || EF.Functions.ILike(i.Resident.FullName, pattern, "\\")
                          || EF.Functions.ILike(i.Room.RoomNumber, pattern, "\\"));
        }

        // Sort/order/page da qua InvoiceListQueryValidator (whitelist, sai -> 400); ThenBy(Id) de phan trang on dinh
        var desc = string.Equals(query.Order, "desc", StringComparison.OrdinalIgnoreCase);
        q = query.Sort?.ToLowerInvariant() switch
        {
            "duedate" => (desc ? q.OrderByDescending(i => i.DueDate) : q.OrderBy(i => i.DueDate)).ThenBy(i => i.Id),
            "total" => (desc ? q.OrderByDescending(i => i.TotalAmount) : q.OrderBy(i => i.TotalAmount)).ThenBy(i => i.Id),
            "invoiceno" => (desc ? q.OrderByDescending(i => i.InvoiceNo) : q.OrderBy(i => i.InvoiceNo)).ThenBy(i => i.Id),
            _ => (desc || query.Sort is null ? q.OrderByDescending(i => i.Month) : q.OrderBy(i => i.Month)).ThenBy(i => i.InvoiceNo).ThenBy(i => i.Id),
        };

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await q.CountAsync(ct);
        var rows = await q.Include(i => i.Resident).Include(i => i.Room).ThenInclude(r => r.Building)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<InvoiceDto>(rows.Select(i => ToDto(i, today)).ToList(), page, pageSize, total);
    }

    public async Task<BillingResult<InvoiceDetailDto>> GetAsync(int id, InvoiceViewer viewer, CancellationToken ct = default)
    {
        var exists = await db.Invoices.AsNoTracking().AnyAsync(i => i.Id == id, ct);
        if (!exists) return BillingResult<InvoiceDetailDto>.NotFound("Invoice not found.");
        var detail = await DetailAsync((await ScopeAsync(viewer, ct)).Where(i => i.Id == id), ct);
        // Resident xem hoa don cua nguoi khac -> 403
        return detail is null ? BillingResult<InvoiceDetailDto>.Forbidden("This invoice does not belong to you.") : BillingResult<InvoiceDetailDto>.Ok(detail);
    }

    public async Task<BillingResult<InvoiceDetailDto>> CancelAsync(int id, CancelInvoiceRequest request, CancellationToken ct = default)
    {
        // Khoa dong hoa don nhu PaymentService (D-77): thanh toan dang ghi cung luc phai xong truoc, tranh huy hoa don da co tien
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Invoices\" WHERE \"Id\" = {id} FOR UPDATE", ct);
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (invoice is null) return BillingResult<InvoiceDetailDto>.NotFound("Invoice not found.");
        if (invoice.Status == InvoiceStatus.Cancelled)
            return BillingResult<InvoiceDetailDto>.Conflict("The invoice has already been cancelled (BR-31).", "BR-31");
        // BR-31: chi huy hoa don chua co thanh toan
        if (invoice.PaidAmount > 0 || await db.Payments.AnyAsync(p => p.InvoiceId == id, ct))
            return BillingResult<InvoiceDetailDto>.Conflict("The invoice already has payments and cannot be cancelled (BR-31).", "BR-31");

        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelReason = request.Reason.Trim();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return BillingResult<InvoiceDetailDto>.Ok((await DetailAsync(db.Invoices.Where(i => i.Id == id), ct))!);
    }

    /// <summary>Resident chi thay hoa don cua ho so gan voi tai khoan dang nhap.</summary>
    private async Task<IQueryable<Invoice>> ScopeAsync(InvoiceViewer viewer, CancellationToken ct)
    {
        var q = db.Invoices.AsNoTracking();
        if (!viewer.IsResident) return q;
        var residentIds = await db.Residents.AsNoTracking().Where(r => r.UserId == viewer.UserId).Select(r => r.Id).ToListAsync(ct);
        return q.Where(i => residentIds.Contains(i.ResidentId));
    }

    private async Task<InvoiceDetailDto?> DetailAsync(IQueryable<Invoice> q, CancellationToken ct)
    {
        var i = await q.AsNoTracking()
            .Include(x => x.Resident).Include(x => x.Room).ThenInclude(r => r.Building)
            .Include(x => x.Lines).Include(x => x.Payments).ThenInclude(p => p.Recorder)
            .AsSplitQuery().FirstOrDefaultAsync(ct);
        if (i is null) return null;
        return new InvoiceDetailDto(ToDto(i, VietnamTime.Today(clock)),
            i.Lines.OrderBy(l => l.LineType).Select(l => new InvoiceLineDto(l.Id, l.LineType.ToString(), l.Description, l.Quantity, l.UnitPrice, l.Amount, l.ReadingId)).ToList(),
            i.Payments.OrderBy(p => p.PaidAt).Select(p => PaymentService.ToDto(p, i.InvoiceNo)).ToList());
    }

    /// <summary>BR-32: qua han = chua huy, con no, DueDate truoc hom nay (gio VN). Khong luu vao DB.</summary>
    public static System.Linq.Expressions.Expression<Func<Invoice, bool>> IsOverdueExpr(DateOnly today) =>
        i => i.Status != InvoiceStatus.Cancelled && i.PaidAmount < i.TotalAmount && i.DueDate < today;

    internal static InvoiceDto ToDto(Invoice i, DateOnly today) => new(
        i.Id, i.InvoiceNo, i.ContractId, i.ResidentId, i.Resident.FullName, i.RoomId, i.Room.Building.Code, i.Room.RoomNumber,
        MonthText.Format(i.Month), i.IssueDate, i.DueDate, i.TotalAmount, i.PaidAmount, i.TotalAmount - i.PaidAmount,
        i.Status.ToString(), IsOverdue(i, today), i.CancelReason);

    /// <summary>Cung dieu kien voi IsOverdueExpr (BR-32), dung khi da co doi tuong trong bo nho; test giu 2 cho luon khop.</summary>
    public static bool IsOverdue(Invoice i, DateOnly today) =>
        i.Status != InvoiceStatus.Cancelled && i.PaidAmount < i.TotalAmount && i.DueDate < today;
}

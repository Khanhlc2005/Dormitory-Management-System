using Dorm.Application.Common;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Billing.Services;

public interface IPaymentService
{
    Task<BillingResult<InvoiceDetailDto>> AddAsync(int invoiceId, CreatePaymentRequest request, int recordedBy, CancellationToken ct = default);
    Task<PagedResult<PaymentDto>> ListAsync(PaymentListQuery query, CancellationToken ct = default);
}

/// <summary>UC14 - Ghi thanh toan. BR-32 -> BR-35. Payment khong sua, khong xoa.</summary>
public class PaymentService(AppDbContext db, TimeProvider clock, IInvoiceService invoices) : IPaymentService
{
    public async Task<BillingResult<InvoiceDetailDto>> AddAsync(int invoiceId, CreatePaymentRequest request, int recordedBy, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var paidAt = request.PaidAt is { } given
            ? (given.Kind == DateTimeKind.Local ? given.ToUniversalTime() : DateTime.SpecifyKind(given, DateTimeKind.Utc))
            : now;

        // BR-35: payment + cap nhat PaidAmount/Status trong 1 transaction; khoa dong hoa don de 2 lan thu cung luc khong vuot so no
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Invoices\" WHERE \"Id\" = {invoiceId} FOR UPDATE", ct);
        var invoice = await db.Invoices.FirstOrDefaultAsync(i => i.Id == invoiceId, ct);
        if (invoice is null) return BillingResult<InvoiceDetailDto>.NotFound("Invoice not found.");

        // BR-34: khong ghi cho hoa don da huy
        if (invoice.Status == InvoiceStatus.Cancelled)
            return BillingResult<InvoiceDetailDto>.Conflict("Payments cannot be recorded for a cancelled invoice (BR-34).", "BR-34");

        // Thu tu kiem (D-76): hoa don da huy (409, BR-34) -> PaidAt sai (400, BR-34) -> vuot so no (409, BR-33).
        // BR-34: IssueDate <= PaidAt (ngay gio VN) <= hien tai.
        // Khong co dung sai cho dong ho client (D-76): bo trong PaidAt thi server lay gio hien tai.
        if (paidAt > now)
            return BillingResult<InvoiceDetailDto>.BadRequest("PaidAt cannot be in the future (BR-34).", "BR-34");
        var paidDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(paidAt, VietnamTime.Zone));
        if (paidDate < invoice.IssueDate)
            return BillingResult<InvoiceDetailDto>.BadRequest($"PaidAt cannot be before the invoice issue date {invoice.IssueDate:yyyy-MM-dd} (BR-34).", "BR-34");

        // BR-33: 0 < Amount <= so con no
        var balance = invoice.TotalAmount - invoice.PaidAmount;
        if (request.Amount > balance)
            return BillingResult<InvoiceDetailDto>.Conflict($"The amount {request.Amount:0} exceeds the outstanding balance {balance:0} (BR-33).", "BR-33");

        db.Payments.Add(new Payment
        {
            InvoiceId = invoice.Id, Amount = request.Amount, PaidAt = paidAt,
            Method = Enum.Parse<PaymentMethod>(request.Method), // validator da kiem Cash | BankTransfer
            ReferenceNo = string.IsNullOrWhiteSpace(request.ReferenceNo) ? null : request.ReferenceNo.Trim(),
            RecordedBy = recordedBy,
        });

        // BR-32: trang thai tinh tu PaidAmount
        invoice.PaidAmount += request.Amount;
        invoice.Status = invoice.PaidAmount == invoice.TotalAmount ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await invoices.GetAsync(invoiceId, new InvoiceViewer(recordedBy, IsResident: false), ct);
    }

    public async Task<PagedResult<PaymentDto>> ListAsync(PaymentListQuery query, CancellationToken ct = default)
    {
        var q = db.Payments.AsNoTracking();
        if (query.From is { } from) { var start = VietnamTime.ToUtcStartOfDay(from); q = q.Where(p => p.PaidAt >= start); }
        if (query.To is { } to) { var end = VietnamTime.ToUtcStartOfDay(to.AddDays(1)); q = q.Where(p => p.PaidAt < end); }

        var asc = string.Equals(query.Order, "asc", StringComparison.OrdinalIgnoreCase);
        q = (asc ? q.OrderBy(p => p.PaidAt) : q.OrderByDescending(p => p.PaidAt)).ThenBy(p => p.Id);

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var total = await q.CountAsync(ct);
        var rows = await q.Include(p => p.Invoice).Include(p => p.Recorder)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<PaymentDto>(rows.Select(p => ToDto(p, p.Invoice.InvoiceNo)).ToList(), page, pageSize, total);
    }

    internal static PaymentDto ToDto(Payment p, string invoiceNo) => new(
        p.Id, p.InvoiceId, invoiceNo, p.Amount, p.PaidAt, p.Method.ToString(), p.ReferenceNo, p.RecordedBy, p.Recorder.FullName);
}

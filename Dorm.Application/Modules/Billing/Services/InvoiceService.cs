using Dorm.Application.Common;
using Dorm.Application.Modules.Billing.Dtos;
using Dorm.Application.Modules.Billing.Validators;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dorm.Application.Modules.Billing.Services;

public interface IInvoiceService
{
    Task<BillingResult<GenerateInvoicesResult>> GenerateAsync(GenerateInvoicesRequest request, CancellationToken ct = default);
    Task<PagedResult<InvoiceDto>> ListAsync(InvoiceListQuery query, InvoiceViewer viewer, CancellationToken ct = default);
    Task<BillingResult<InvoiceDetailDto>> GetAsync(int id, InvoiceViewer viewer, CancellationToken ct = default);
    Task<BillingResult<InvoiceDetailDto>> CancelAsync(int id, CancelInvoiceRequest request, CancellationToken ct = default);
}

/// <summary>UC12 - Sinh hoa don thang M. BR-25 -> BR-31.</summary>
public partial class InvoiceService(AppDbContext db, TimeProvider clock) : IInvoiceService
{
    /// <summary>BR-31: han thanh toan = ngay lap + 10 ngay.</summary>
    public const int DueDays = 10;

    private sealed record Stay(Contract Contract, int RoomId, int Days);

    public async Task<BillingResult<GenerateInvoicesResult>> GenerateAsync(GenerateInvoicesRequest request, CancellationToken ct = default)
    {
        MonthText.TryParse(request.Month, out var month); // validator da kiem dinh dang
        var today = VietnamTime.Today(clock);
        var monthEnd = month.AddMonths(1).AddDays(-1);
        var daysInMonth = monthEnd.Day;

        // BR-25: chi sinh cho thang da ket thuc
        if (month >= new DateOnly(today.Year, today.Month, 1))
            return BillingResult<GenerateInvoicesResult>.BadRequest(
                $"Invoices can only be generated for months that have ended (before {today:yyyy-MM}) (BR-25).", "BR-25");

        // BR-25: hop dong co >= 1 ngay trong M. Hop dong da cham dut tinh den ngay TerminatedAt (D-73).
        var contracts = await db.Contracts.AsNoTracking().Include(c => c.Bed)
            .Where(c => c.StartDate <= monthEnd && c.EndDate >= month
                        && (c.Status == ContractStatus.Active
                            || (c.Status == ContractStatus.Terminated && c.TerminatedAt != null && c.TerminatedAt >= month)))
            .ToListAsync(ct);
        var stays = contracts
            .Select(c => new Stay(c, c.Bed.RoomId, DaysIn(c, month, monthEnd)))
            .Where(s => s.Days > 0)
            .ToList();

        var readings = await db.UtilityReadings.AsNoTracking().Include(r => r.Tariff)
            .Where(r => r.Month == month).ToListAsync(ct);
        var roomIds = stays.Select(s => s.RoomId).Concat(readings.Select(r => r.RoomId)).Distinct().ToList();
        var rooms = await db.Rooms.AsNoTracking().Include(r => r.Building)
            .Where(r => roomIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);

        // BR-30: hop dong da co hoa don chua huy thang M -> bo qua (sinh lai khong tao trung)
        var invoiced = (await db.Invoices.AsNoTracking()
            .Where(i => i.Month == month && i.Status != InvoiceStatus.Cancelled)
            .Select(i => i.ContractId).ToListAsync(ct)).ToHashSet();
        var usedNumbers = (await db.Invoices.AsNoTracking()
            .Where(i => i.Month == month).Select(i => i.InvoiceNo).ToListAsync(ct)).ToHashSet();

        var missing = new List<MissingReadingRoomDto>();
        var vacant = new List<VacantRoomDto>();
        var created = new List<Invoice>();
        var skipped = 0;

        foreach (var roomId in roomIds.Order())
        {
            var room = rooms[roomId];
            var roomStays = stays.Where(s => s.RoomId == roomId).OrderBy(s => s.Contract.Id).ToList();
            var electricity = readings.FirstOrDefault(r => r.RoomId == roomId && r.UtilityType == UtilityType.Electricity);
            var water = readings.FirstOrDefault(r => r.RoomId == roomId && r.UtilityType == UtilityType.Water);

            // BR-29: co tieu thu nhung khong ai o -> khong lap, bao vacant
            if (roomStays.Count == 0)
            {
                if ((electricity?.Consumption ?? 0) > 0 || (water?.Consumption ?? 0) > 0)
                    vacant.Add(new(roomId, room.Building.Code, room.RoomNumber, electricity?.Consumption ?? 0, water?.Consumption ?? 0));
                continue;
            }

            // BR-29: thieu chi so dien hoac nuoc -> bo qua ca phong
            if (electricity is null || water is null)
            {
                var types = new List<string>();
                if (electricity is null) types.Add(nameof(UtilityType.Electricity));
                if (water is null) types.Add(nameof(UtilityType.Water));
                missing.Add(new(roomId, room.Building.Code, room.RoomNumber, types));
                continue;
            }

            // BR-27, BR-28: chia theo resident-days, lam tron xuong; phan le vao hop dong co ContractId nho nhat
            var totalDays = roomStays.Sum(s => s.Days);
            var electricityShares = Split(electricity, roomStays, totalDays);
            var waterShares = Split(water, roomStays, totalDays);

            foreach (var (stay, index) in roomStays.Select((s, i) => (s, i)))
            {
                if (invoiced.Contains(stay.Contract.Id)) { skipped++; continue; }

                var invoice = new Invoice
                {
                    InvoiceNo = NextNumber(month, stay.Contract.Id, usedNumbers),
                    ContractId = stay.Contract.Id, ResidentId = stay.Contract.ResidentId, RoomId = roomId,
                    Month = month, IssueDate = today, DueDate = today.AddDays(DueDays),
                    Status = InvoiceStatus.Unpaid,
                };
                // BR-26: tien phong theo so ngay hop dong trong M. Quantity (ty le ngay, 4 so le) chi de hien thi;
                // Amount = floor(MonthlyRent * ngay / so ngay thang), nen Quantity x UnitPrice co the lech Amount < 1 d.
                invoice.Lines.Add(new InvoiceLine
                {
                    LineType = InvoiceLineType.Rent,
                    Description = $"Rent {MonthText.Format(month)} ({stay.Days}/{daysInMonth} days)",
                    Quantity = Math.Round((decimal)stay.Days / daysInMonth, 4),
                    UnitPrice = stay.Contract.MonthlyRent,
                    Amount = Math.Floor(stay.Contract.MonthlyRent * stay.Days / daysInMonth),
                });
                invoice.Lines.Add(UtilityLine(InvoiceLineType.Electricity, electricity, stay, totalDays, electricityShares[index]));
                invoice.Lines.Add(UtilityLine(InvoiceLineType.Water, water, stay, totalDays, waterShares[index]));
                invoice.TotalAmount = invoice.Lines.Sum(l => l.Amount);
                created.Add(invoice);
            }
        }

        // BR-30: ca lan sinh trong 1 transaction
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Invoices.AddRange(created);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await tx.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return BillingResult<GenerateInvoicesResult>.Conflict(
                $"Invoices for {MonthText.Format(month)} are being generated by another request; please try again (BR-30).", "BR-30");
        }

        return BillingResult<GenerateInvoicesResult>.Ok(new(
            MonthText.Format(month),
            created.Select(i => new GeneratedInvoiceDto(i.Id, i.InvoiceNo, i.ContractId, i.ResidentId, i.RoomId, i.TotalAmount)).ToList(),
            skipped, missing, vacant));
    }

    /// <summary>So ngay hop dong trong M (tinh ca ngay dau, ngay cuoi). Hop dong cham dut tinh den TerminatedAt.</summary>
    public static int DaysIn(Contract c, DateOnly month, DateOnly monthEnd)
    {
        var end = c.Status == ContractStatus.Terminated && c.TerminatedAt is { } t && t < c.EndDate ? t : c.EndDate;
        var from = c.StartDate > month ? c.StartDate : month;
        var to = end < monthEnd ? end : monthEnd;
        return to < from ? 0 : to.DayNumber - from.DayNumber + 1;
    }

    /// <summary>
    /// BR-27, BR-28: phan cua tung nguoi = floor(tien * ngay_i / tong ngay); phan le cong vao nguoi dau (ContractId nho nhat).
    /// Chia luon tren tat ca hop dong cua phong (ke ca hop dong da co hoa don) nen moi hop dong luon nhan cung mot phan:
    /// sinh lai sau khi huy 1 hoa don khong lam mat hay nhan doi phan le (D-78).
    /// </summary>
    private static decimal[] Split(UtilityReading reading, List<Stay> stays, int totalDays)
    {
        var cost = reading.Consumption * reading.Tariff.UnitPrice;
        var shares = stays.Select(s => Math.Floor(cost * s.Days / totalDays)).ToArray();
        shares[0] += Math.Floor(cost) - shares.Sum();
        return shares;
    }

    private static InvoiceLine UtilityLine(InvoiceLineType type, UtilityReading reading, Stay stay, int totalDays, decimal amount) => new()
    {
        LineType = type,
        Description = $"{(type == InvoiceLineType.Electricity ? "Electricity" : "Water")} {MonthText.Format(reading.Month)}: " +
                      $"{reading.Consumption} x {reading.Tariff.UnitPrice:0} split {stay.Days}/{totalDays} resident-days",
        Quantity = Math.Round(reading.Consumption * stay.Days / totalDays, 4),
        UnitPrice = reading.Tariff.UnitPrice,
        Amount = amount,
        ReadingId = reading.Id,
    };

    /// <summary>INV-yyyyMM-{ContractId:D5}; neu so do da dung (hoa don cu da huy) thi them -2, -3... (D-74).</summary>
    private static string NextNumber(DateOnly month, int contractId, HashSet<string> used)
    {
        var baseNo = $"INV-{month:yyyyMM}-{contractId:D5}";
        var no = baseNo;
        for (var n = 2; used.Contains(no); n++) no = $"{baseNo}-{n}";
        used.Add(no);
        return no;
    }
}

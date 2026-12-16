using System.Globalization;
using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Dorm.Application.Modules.Service.Services;

public sealed class ReportService(
    AppDbContext db,
    TimeProvider timeProvider,
    IConfiguration configuration) : IReportService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(DashboardQuery query, CancellationToken ct = default)
    {
        var range = ParseRange(query);
        var todayVn = VietnamTime.Today(timeProvider);

        // 1. Cho o & ty le lap day (BR-06, muc 8.1; D-98: theo Capacity cua phong, khong con giuong)
        var roomsQuery = db.Rooms
            .AsNoTracking()
            .Where(r => r.IsActive && r.Building.IsActive);

        if (query.BuildingId.HasValue)
            roomsQuery = roomsQuery.Where(r => r.BuildingId == query.BuildingId.Value);

        var totalCapacity = await roomsQuery.SumAsync(r => (int?)r.Capacity, ct) ?? 0;
        var usableCapacity = totalCapacity;

        var occupiedCapacity = await roomsQuery
            .SelectMany(r => r.Contracts)
            .CountAsync(c =>
                c.Status == ContractStatus.Active &&
                c.StartDate <= range.ReferenceDate &&
                range.ReferenceDate <= c.EndDate, ct);

        var availableCapacity = Math.Max(0, usableCapacity - occupiedCapacity);
        var occupancyRate = ReportCalculations.CalculateOccupancyRate(occupiedCapacity, usableCapacity);

        // 2. Hoa don & thanh toan (Billing — bo hoa don Cancelled, BR-31/32, muc 8.1)
        var invoicesQuery = db.Invoices
            .AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Cancelled && i.Month >= range.FromMonth && i.Month <= range.ToMonth);

        if (query.BuildingId.HasValue)
            invoicesQuery = invoicesQuery.Where(i => i.Room.BuildingId == query.BuildingId.Value);

        var invoiceAgg = await invoicesQuery
            .Select(i => new { i.TotalAmount, i.PaidAmount })
            .ToListAsync(ct);

        var totalBilled = invoiceAgg.Sum(i => i.TotalAmount);
        var outstandingCharges = invoiceAgg.Sum(i => Math.Max(0m, i.TotalAmount - i.PaidAmount));

        // Overdue (BR-32): hoa don chua huy, con no > 0 va DueDate < hom nay (gio VN)
        var overdueQuery = db.Invoices
            .AsNoTracking()
            .Where(i =>
                i.Status != InvoiceStatus.Cancelled &&
                i.TotalAmount > i.PaidAmount &&
                i.DueDate < todayVn);

        if (query.BuildingId.HasValue)
            overdueQuery = overdueQuery.Where(i => i.Room.BuildingId == query.BuildingId.Value);

        var overdueRows = await overdueQuery
            .Select(i => i.TotalAmount - i.PaidAmount)
            .ToListAsync(ct);

        var overdueInvoiceCount = overdueRows.Count;
        var overdueAmount = overdueRows.Sum();

        // Revenue: tong Payment.Amount co PaidAt trong khoang loc
        var paymentsQuery = db.Payments
            .AsNoTracking()
            .Where(p =>
                p.Invoice.Status != InvoiceStatus.Cancelled &&
                p.PaidAt >= range.FromUtc &&
                p.PaidAt < range.ToUtcExclusive);

        if (query.BuildingId.HasValue)
            paymentsQuery = paymentsQuery.Where(p => p.Invoice.Room.BuildingId == query.BuildingId.Value);

        var revenue = await paymentsQuery.SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        // 3. Tieu thu dien/nuoc (tinh ca phong trong, muc 8.1)
        var readingsQuery = db.UtilityReadings
            .AsNoTracking()
            .Where(r => r.Month >= range.FromMonth && r.Month <= range.ToMonth);

        if (query.BuildingId.HasValue)
            readingsQuery = readingsQuery.Where(r => r.Room.BuildingId == query.BuildingId.Value);

        var readings = await readingsQuery
            .Select(r => new { r.UtilityType, Consumption = r.CurrentReading - r.PreviousReading })
            .ToListAsync(ct);

        var electricityKwh = readings.Where(r => r.UtilityType == UtilityType.Electricity).Sum(r => r.Consumption);
        var waterM3 = readings.Where(r => r.UtilityType == UtilityType.Water).Sum(r => r.Consumption);

        // 4. Sua chua (BR-40)
        var repairsQuery = db.MaintenanceRequests
            .AsNoTracking()
            .Where(r => r.CreatedAt >= range.FromUtc && r.CreatedAt < range.ToUtcExclusive);

        if (query.BuildingId.HasValue)
            repairsQuery = repairsQuery.Where(r => r.Room.BuildingId == query.BuildingId.Value);

        var repairStatuses = await repairsQuery.Select(r => r.Status).ToListAsync(ct);

        var repairsSummary = new RepairStatusSummaryDto(
            OpenRepairs: ReportCalculations.CountOpenRepairs(repairStatuses),
            Submitted: repairStatuses.Count(s => s == RepairStatus.Submitted),
            Assigned: repairStatuses.Count(s => s == RepairStatus.Assigned),
            InProgress: repairStatuses.Count(s => s == RepairStatus.InProgress),
            Completed: repairStatuses.Count(s => s == RepairStatus.Completed),
            Rejected: repairStatuses.Count(s => s == RepairStatus.Rejected),
            Cancelled: repairStatuses.Count(s => s == RepairStatus.Cancelled));

        return new DashboardSummaryDto(
            FromMonth: range.FromMonthText,
            ToMonth: range.ToMonthText,
            ReferenceDate: range.ReferenceDate,
            OccupancyRate: occupancyRate,
            Capacity: new CapacitySummaryDto(totalCapacity, usableCapacity, occupiedCapacity, availableCapacity),
            Revenue: revenue,
            TotalBilled: totalBilled,
            OutstandingCharges: outstandingCharges,
            OverdueInvoiceCount: overdueInvoiceCount,
            OverdueAmount: overdueAmount,
            ElectricityKwh: electricityKwh,
            WaterM3: waterM3,
            Repairs: repairsSummary);
    }

    public async Task<DashboardByBuildingDto> GetByBuildingAsync(DashboardQuery query, CancellationToken ct = default)
    {
        var range = ParseRange(query);

        var buildingsQuery = db.Buildings.AsNoTracking().Where(b => b.IsActive);
        if (query.BuildingId.HasValue)
            buildingsQuery = buildingsQuery.Where(b => b.Id == query.BuildingId.Value);

        var buildings = await buildingsQuery
            .OrderBy(b => b.Code)
            .Select(b => new { b.Id, b.Code, b.Name })
            .ToListAsync(ct);

        var buildingIds = buildings.Select(b => b.Id).ToList();

        var roomsByBuilding = await db.Rooms
            .AsNoTracking()
            .Where(r => r.IsActive && buildingIds.Contains(r.BuildingId))
            .GroupBy(r => r.BuildingId)
            .Select(g => new { BuildingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BuildingId, x => x.Count, ct);

        var capacityByBuilding = await db.Rooms
            .AsNoTracking()
            .Where(r => r.IsActive && buildingIds.Contains(r.BuildingId))
            .GroupBy(r => r.BuildingId)
            .Select(g => new { BuildingId = g.Key, Capacity = g.Sum(r => r.Capacity) })
            .ToDictionaryAsync(x => x.BuildingId, x => x.Capacity, ct);

        var occupiedByBuilding = await db.Contracts
            .AsNoTracking()
            .Where(c =>
                c.Room.IsActive &&
                buildingIds.Contains(c.Room.BuildingId) &&
                c.Status == ContractStatus.Active &&
                c.StartDate <= range.ReferenceDate &&
                range.ReferenceDate <= c.EndDate)
            .GroupBy(c => c.Room.BuildingId)
            .Select(g => new { BuildingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.BuildingId, x => x.Count, ct);

        var readings = await db.UtilityReadings
            .AsNoTracking()
            .Where(r =>
                buildingIds.Contains(r.Room.BuildingId) &&
                r.Month >= range.FromMonth &&
                r.Month <= range.ToMonth)
            .Select(r => new
            {
                r.Room.BuildingId,
                r.UtilityType,
                Consumption = r.CurrentReading - r.PreviousReading
            })
            .ToListAsync(ct);

        var invoices = await db.Invoices
            .AsNoTracking()
            .Where(i =>
                i.Status != InvoiceStatus.Cancelled &&
                buildingIds.Contains(i.Room.BuildingId) &&
                i.Month >= range.FromMonth &&
                i.Month <= range.ToMonth)
            .Select(i => new { i.Room.BuildingId, i.TotalAmount, i.PaidAmount })
            .ToListAsync(ct);

        var payments = await db.Payments
            .AsNoTracking()
            .Where(p =>
                p.Invoice.Status != InvoiceStatus.Cancelled &&
                buildingIds.Contains(p.Invoice.Room.BuildingId) &&
                p.PaidAt >= range.FromUtc &&
                p.PaidAt < range.ToUtcExclusive)
            .Select(p => new { p.Invoice.Room.BuildingId, p.Amount })
            .ToListAsync(ct);

        var repairs = await db.MaintenanceRequests
            .AsNoTracking()
            .Where(r =>
                buildingIds.Contains(r.Room.BuildingId) &&
                r.CreatedAt >= range.FromUtc &&
                r.CreatedAt < range.ToUtcExclusive)
            .Select(r => new { r.Room.BuildingId, r.Status })
            .ToListAsync(ct);

        var rows = new List<BuildingSummaryRowDto>(buildings.Count);
        foreach (var b in buildings)
        {
            var totalCapacity = capacityByBuilding.GetValueOrDefault(b.Id, 0);
            var usableCapacity = totalCapacity;
            var occupiedCapacity = occupiedByBuilding.GetValueOrDefault(b.Id, 0);
            var bReadings = readings.Where(r => r.BuildingId == b.Id).ToList();
            var bInvoices = invoices.Where(i => i.BuildingId == b.Id).ToList();
            var bRevenue = payments.Where(p => p.BuildingId == b.Id).Sum(p => p.Amount);
            var bRepairs = repairs.Where(r => r.BuildingId == b.Id).Select(r => r.Status).ToList();

            rows.Add(new BuildingSummaryRowDto(
                BuildingId: b.Id,
                BuildingCode: b.Code,
                BuildingName: b.Name,
                TotalRooms: roomsByBuilding.GetValueOrDefault(b.Id, 0),
                TotalCapacity: totalCapacity,
                UsableCapacity: usableCapacity,
                OccupiedCapacity: occupiedCapacity,
                OccupancyRate: ReportCalculations.CalculateOccupancyRate(occupiedCapacity, usableCapacity),
                ElectricityKwh: bReadings.Where(r => r.UtilityType == UtilityType.Electricity).Sum(r => r.Consumption),
                WaterM3: bReadings.Where(r => r.UtilityType == UtilityType.Water).Sum(r => r.Consumption),
                BilledAmount: bInvoices.Sum(i => i.TotalAmount),
                Revenue: bRevenue,
                OutstandingAmount: bInvoices.Sum(i => Math.Max(0m, i.TotalAmount - i.PaidAmount)),
                OpenRepairs: ReportCalculations.CountOpenRepairs(bRepairs),
                CompletedRepairs: bRepairs.Count(s => s == RepairStatus.Completed)));
        }

        var sumTotalRooms = rows.Sum(x => x.TotalRooms);
        var sumTotalCapacity = rows.Sum(x => x.TotalCapacity);
        var sumUsableCapacity = rows.Sum(x => x.UsableCapacity);
        var sumOccupiedCapacity = rows.Sum(x => x.OccupiedCapacity);

        var totalRow = new BuildingSummaryRowDto(
            BuildingId: null,
            BuildingCode: "TOTAL",
            BuildingName: "Total",
            TotalRooms: sumTotalRooms,
            TotalCapacity: sumTotalCapacity,
            UsableCapacity: sumUsableCapacity,
            OccupiedCapacity: sumOccupiedCapacity,
            OccupancyRate: ReportCalculations.CalculateOccupancyRate(sumOccupiedCapacity, sumUsableCapacity),
            ElectricityKwh: rows.Sum(x => x.ElectricityKwh),
            WaterM3: rows.Sum(x => x.WaterM3),
            BilledAmount: rows.Sum(x => x.BilledAmount),
            Revenue: rows.Sum(x => x.Revenue),
            OutstandingAmount: rows.Sum(x => x.OutstandingAmount),
            OpenRepairs: rows.Sum(x => x.OpenRepairs),
            CompletedRepairs: rows.Sum(x => x.CompletedRepairs));

        return new DashboardByBuildingDto(range.FromMonthText, range.ToMonthText, rows, totalRow);
    }

    public async Task<IReadOnlyList<MonthlyReportPointDto>> GetMonthlyAsync(DashboardQuery query, CancellationToken ct = default)
    {
        var range = ParseRange(query);

        var repairsQuery = db.MaintenanceRequests
            .AsNoTracking()
            .Where(r => r.CreatedAt >= range.FromUtc && r.CreatedAt < range.ToUtcExclusive);
        var invoicesQuery = db.Invoices
            .AsNoTracking()
            .Where(i => i.Status != InvoiceStatus.Cancelled && i.Month >= range.FromMonth && i.Month <= range.ToMonth);
        var paymentsQuery = db.Payments
            .AsNoTracking()
            .Where(p => p.Invoice.Status != InvoiceStatus.Cancelled && p.PaidAt >= range.FromUtc && p.PaidAt < range.ToUtcExclusive);
        var readingsQuery = db.UtilityReadings
            .AsNoTracking()
            .Where(r => r.Month >= range.FromMonth && r.Month <= range.ToMonth);

        if (query.BuildingId.HasValue)
        {
            var bid = query.BuildingId.Value;
            repairsQuery = repairsQuery.Where(r => r.Room.BuildingId == bid);
            invoicesQuery = invoicesQuery.Where(i => i.Room.BuildingId == bid);
            paymentsQuery = paymentsQuery.Where(p => p.Invoice.Room.BuildingId == bid);
            readingsQuery = readingsQuery.Where(r => r.Room.BuildingId == bid);
        }

        var repairs = await repairsQuery.Select(r => new { r.CreatedAt, r.CompletedAt, r.Status }).ToListAsync(ct);
        var invoices = await invoicesQuery.Select(i => new { i.Month, i.TotalAmount }).ToListAsync(ct);
        var payments = await paymentsQuery.Select(p => new { p.PaidAt, p.Amount }).ToListAsync(ct);
        var readings = await readingsQuery
            .Select(r => new { r.Month, r.UtilityType, Consumption = r.CurrentReading - r.PreviousReading })
            .ToListAsync(ct);

        var points = new List<MonthlyReportPointDto>();
        var cursor = range.FromMonth;
        while (cursor <= range.ToMonth)
        {
            var mStartUtc = VietnamTime.ToUtcStartOfDay(cursor);
            var mEndUtc = VietnamTime.ToUtcStartOfDay(cursor.AddMonths(1));

            points.Add(new MonthlyReportPointDto(
                Month: cursor.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                BilledAmount: invoices.Where(i => i.Month == cursor).Sum(i => i.TotalAmount),
                CollectedAmount: payments.Where(p => p.PaidAt >= mStartUtc && p.PaidAt < mEndUtc).Sum(p => p.Amount),
                ElectricityKwh: readings.Where(r => r.Month == cursor && r.UtilityType == UtilityType.Electricity).Sum(r => r.Consumption),
                WaterM3: readings.Where(r => r.Month == cursor && r.UtilityType == UtilityType.Water).Sum(r => r.Consumption),
                NewRepairs: repairs.Count(r => r.CreatedAt >= mStartUtc && r.CreatedAt < mEndUtc),
                CompletedRepairs: repairs.Count(r =>
                    r.Status == RepairStatus.Completed &&
                    r.CompletedAt.HasValue &&
                    r.CompletedAt.Value >= mStartUtc &&
                    r.CompletedAt.Value < mEndUtc)));

            cursor = cursor.AddMonths(1);
        }

        return points;
    }

    public async Task<IReadOnlyList<AbnormalUsageDto>> GetAbnormalUsageAsync(DashboardQuery query, CancellationToken ct = default)
    {
        var range = ParseRange(query);

        UtilityType? filterType = null;
        if (!string.IsNullOrWhiteSpace(query.UtilityType))
        {
            if (!Enum.TryParse<UtilityType>(query.UtilityType.Trim(), ignoreCase: true, out var parsed))
                throw new BadRequestException("UtilityType only accepts 'Electricity' or 'Water'.");
            filterType = parsed;
        }

        var highFactor = configuration.GetValue("AbnormalUsage:High", 1.5m);
        var lowFactor = configuration.GetValue("AbnormalUsage:Low", 0.5m);

        var targetMonth = range.ToMonth;
        var targetMonthEnd = new DateOnly(targetMonth.Year, targetMonth.Month, DateTime.DaysInMonth(targetMonth.Year, targetMonth.Month));

        var currentReadingsQuery = db.UtilityReadings
            .AsNoTracking()
            .Where(r => r.Month == targetMonth);

        if (query.BuildingId.HasValue)
            currentReadingsQuery = currentReadingsQuery.Where(r => r.Room.BuildingId == query.BuildingId.Value);
        if (filterType.HasValue)
            currentReadingsQuery = currentReadingsQuery.Where(r => r.UtilityType == filterType.Value);

        var currentReadings = await currentReadingsQuery
            .Select(r => new
            {
                r.RoomId,
                r.Room.RoomNumber,
                BuildingCode = r.Room.Building.Code,
                r.UtilityType,
                Consumption = r.CurrentReading - r.PreviousReading
            })
            .ToListAsync(ct);

        if (currentReadings.Count == 0)
            return [];

        var roomIds = currentReadings.Select(r => r.RoomId).Distinct().ToList();

        // Lay cac chi so truoc targetMonth cua cac phong nay de tinh trung binh toi da 3 thang truoc co du lieu (muc 8.1)
        var priorReadings = await db.UtilityReadings
            .AsNoTracking()
            .Where(r => roomIds.Contains(r.RoomId) && r.Month < targetMonth)
            .OrderByDescending(r => r.Month)
            .Select(r => new
            {
                r.RoomId,
                r.UtilityType,
                Consumption = r.CurrentReading - r.PreviousReading
            })
            .ToListAsync(ct);

        // Xac dinh phong co nguoi o trong targetMonth (de xet co "Zero")
        var occupiedRoomIds = (await db.Contracts
            .AsNoTracking()
            .Where(c =>
                roomIds.Contains(c.RoomId) &&
                c.Status == ContractStatus.Active &&
                c.StartDate <= targetMonthEnd &&
                c.EndDate >= targetMonth)
            .Select(c => c.RoomId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        var results = new List<AbnormalUsageDto>();
        foreach (var cur in currentReadings)
        {
            var history = priorReadings
                .Where(p => p.RoomId == cur.RoomId && p.UtilityType == cur.UtilityType)
                .Take(3)
                .ToList();

            decimal? avg = history.Count > 0
                ? Math.Round(history.Average(h => h.Consumption), 2, MidpointRounding.AwayFromZero)
                : null;

            var flag = ReportCalculations.ClassifyAbnormalUsage(
                cur.Consumption,
                avg,
                occupiedRoomIds.Contains(cur.RoomId),
                highFactor,
                lowFactor);

            if (flag is null) continue;

            decimal? deviationPct = avg is > 0
                ? Math.Round((cur.Consumption - avg.Value) / avg.Value * 100m, 1, MidpointRounding.AwayFromZero)
                : null;

            results.Add(new AbnormalUsageDto(
                RoomId: cur.RoomId,
                RoomNumber: cur.RoomNumber,
                BuildingCode: cur.BuildingCode,
                Month: range.ToMonthText,
                UtilityType: cur.UtilityType.ToString(),
                Consumption: cur.Consumption,
                ThreeMonthAverage: avg ?? 0m,
                DeviationPercent: deviationPct,
                Flag: flag));
        }

        return results.OrderBy(r => r.BuildingCode).ThenBy(r => r.RoomNumber).ToList();
    }

    private DateRange ParseRange(DashboardQuery query)
    {
        var todayVn = VietnamTime.Today(timeProvider);
        var defaultTo = new DateOnly(todayVn.Year, todayVn.Month, 1);
        var defaultFrom = defaultTo.AddMonths(-5);

        var fromMonth = string.IsNullOrWhiteSpace(query.From) ? defaultFrom : ParseYearMonth(query.From, "from");
        var toMonth = string.IsNullOrWhiteSpace(query.To) ? defaultTo : ParseYearMonth(query.To, "to");

        if (fromMonth > toMonth)
            throw new BadRequestException("Parameter 'from' cannot be later than 'to'.");

        var fromUtc = VietnamTime.ToUtcStartOfDay(fromMonth);
        var toUtcExclusive = VietnamTime.ToUtcStartOfDay(toMonth.AddMonths(1));

        var lastDayOfTo = new DateOnly(toMonth.Year, toMonth.Month, DateTime.DaysInMonth(toMonth.Year, toMonth.Month));
        var referenceDate = lastDayOfTo > todayVn ? todayVn : lastDayOfTo;

        return new DateRange(
            fromMonth,
            toMonth,
            fromMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            toMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            fromUtc,
            toUtcExclusive,
            referenceDate);
    }

    private static DateOnly ParseYearMonth(string value, string paramName)
    {
        if (!DateOnly.TryParseExact(value.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new BadRequestException($"Parameter '{paramName}' must use the yyyy-MM format (e.g. 2026-11).");
        return date;
    }

    private sealed record DateRange(
        DateOnly FromMonth,
        DateOnly ToMonth,
        string FromMonthText,
        string ToMonthText,
        DateTime FromUtc,
        DateTime ToUtcExclusive,
        DateOnly ReferenceDate);
}

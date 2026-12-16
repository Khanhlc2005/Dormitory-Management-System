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

        // 1. Giuong & ty le lap day (BR-06, muc 8.1)
        var bedsQuery = db.Beds
            .AsNoTracking()
            .Where(b => b.Room.IsActive && b.Room.Building.IsActive);

        if (query.BuildingId.HasValue)
            bedsQuery = bedsQuery.Where(b => b.Room.BuildingId == query.BuildingId.Value);

        var beds = await bedsQuery
            .Select(b => new { b.Id, b.Status })
            .ToListAsync(ct);

        var totalBeds = beds.Count;
        var maintenanceBeds = beds.Count(b => b.Status == BedStatus.Maintenance);
        var usableBedIds = beds.Where(b => b.Status != BedStatus.Maintenance).Select(b => b.Id).ToHashSet();
        var usableBeds = usableBedIds.Count;

        var occupiedBeds = usableBedIds.Count == 0
            ? 0
            : await db.Contracts
                .AsNoTracking()
                .Where(c =>
                    usableBedIds.Contains(c.BedId) &&
                    c.Status == ContractStatus.Active &&
                    c.StartDate <= range.ReferenceDate &&
                    range.ReferenceDate <= c.EndDate)
                .Select(c => c.BedId)
                .Distinct()
                .CountAsync(ct);

        var availableBeds = Math.Max(0, usableBeds - occupiedBeds);
        var occupancyRate = ReportCalculations.CalculateOccupancyRate(occupiedBeds, usableBeds);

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

        // 4. Sua chua (BR-40). Don dang mo (Submitted/Assigned/InProgress) dem tai thoi diem hien tai, khong loc theo ky,
        // khop badge "open" o sidebar (issue #41). Don da dong (Completed/Rejected/Cancelled) van tinh theo ky.
        var repairsQuery = db.MaintenanceRequests.AsNoTracking().AsQueryable();
        if (query.BuildingId.HasValue)
            repairsQuery = repairsQuery.Where(r => r.Room.BuildingId == query.BuildingId.Value);

        var openStatuses = await repairsQuery
            .Where(r => r.Status == RepairStatus.Submitted || r.Status == RepairStatus.Assigned || r.Status == RepairStatus.InProgress)
            .Select(r => r.Status)
            .ToListAsync(ct);
        var repairStatuses = await repairsQuery
            .Where(r => r.CreatedAt >= range.FromUtc && r.CreatedAt < range.ToUtcExclusive)
            .Select(r => r.Status)
            .ToListAsync(ct);

        var repairsSummary = new RepairStatusSummaryDto(
            OpenRepairs: ReportCalculations.CountOpenRepairs(openStatuses),
            Submitted: openStatuses.Count(s => s == RepairStatus.Submitted),
            Assigned: openStatuses.Count(s => s == RepairStatus.Assigned),
            InProgress: openStatuses.Count(s => s == RepairStatus.InProgress),
            Completed: repairStatuses.Count(s => s == RepairStatus.Completed),
            Rejected: repairStatuses.Count(s => s == RepairStatus.Rejected),
            Cancelled: repairStatuses.Count(s => s == RepairStatus.Cancelled));

        return new DashboardSummaryDto(
            FromMonth: range.FromMonthText,
            ToMonth: range.ToMonthText,
            ReferenceDate: range.ReferenceDate,
            OccupancyRate: occupancyRate,
            Beds: new BedStatusSummaryDto(totalBeds, usableBeds, occupiedBeds, availableBeds, maintenanceBeds),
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

        var beds = await db.Beds
            .AsNoTracking()
            .Where(b => b.Room.IsActive && buildingIds.Contains(b.Room.BuildingId))
            .Select(b => new { b.Id, b.Room.BuildingId, b.Status })
            .ToListAsync(ct);

        var usableBedIds = beds.Where(b => b.Status != BedStatus.Maintenance).Select(b => b.Id).ToHashSet();

        var occupiedBedSet = usableBedIds.Count == 0
            ? new HashSet<int>()
            : (await db.Contracts
                .AsNoTracking()
                .Where(c =>
                    usableBedIds.Contains(c.BedId) &&
                    c.Status == ContractStatus.Active &&
                    c.StartDate <= range.ReferenceDate &&
                    range.ReferenceDate <= c.EndDate)
                .Select(c => c.BedId)
                .Distinct()
                .ToListAsync(ct)).ToHashSet();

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

        // Don dang mo: tinh hien tai (issue #41); don hoan thanh: tinh theo ky
        var repairs = await db.MaintenanceRequests
            .AsNoTracking()
            .Where(r =>
                buildingIds.Contains(r.Room.BuildingId) &&
                ((r.Status == RepairStatus.Submitted || r.Status == RepairStatus.Assigned || r.Status == RepairStatus.InProgress) ||
                 (r.CreatedAt >= range.FromUtc && r.CreatedAt < range.ToUtcExclusive)))
            .Select(r => new { r.Room.BuildingId, r.Status })
            .ToListAsync(ct);

        var rows = new List<BuildingSummaryRowDto>(buildings.Count);
        foreach (var b in buildings)
        {
            var bBeds = beds.Where(x => x.BuildingId == b.Id).ToList();
            var totalBeds = bBeds.Count;
            var usableBeds = bBeds.Count(x => x.Status != BedStatus.Maintenance);
            var occupiedBeds = bBeds.Count(x => x.Status != BedStatus.Maintenance && occupiedBedSet.Contains(x.Id));
            var bReadings = readings.Where(r => r.BuildingId == b.Id).ToList();
            var bInvoices = invoices.Where(i => i.BuildingId == b.Id).ToList();
            var bRevenue = payments.Where(p => p.BuildingId == b.Id).Sum(p => p.Amount);
            var bRepairs = repairs.Where(r => r.BuildingId == b.Id).Select(r => r.Status).ToList();

            rows.Add(new BuildingSummaryRowDto(
                BuildingId: b.Id,
                BuildingCode: b.Code,
                BuildingName: b.Name,
                TotalRooms: roomsByBuilding.GetValueOrDefault(b.Id, 0),
                TotalBeds: totalBeds,
                UsableBeds: usableBeds,
                OccupiedBeds: occupiedBeds,
                OccupancyRate: ReportCalculations.CalculateOccupancyRate(occupiedBeds, usableBeds),
                ElectricityKwh: bReadings.Where(r => r.UtilityType == UtilityType.Electricity).Sum(r => r.Consumption),
                WaterM3: bReadings.Where(r => r.UtilityType == UtilityType.Water).Sum(r => r.Consumption),
                BilledAmount: bInvoices.Sum(i => i.TotalAmount),
                Revenue: bRevenue,
                OutstandingAmount: bInvoices.Sum(i => Math.Max(0m, i.TotalAmount - i.PaidAmount)),
                OpenRepairs: ReportCalculations.CountOpenRepairs(bRepairs),
                CompletedRepairs: bRepairs.Count(s => s == RepairStatus.Completed)));
        }

        var sumTotalRooms = rows.Sum(x => x.TotalRooms);
        var sumTotalBeds = rows.Sum(x => x.TotalBeds);
        var sumUsableBeds = rows.Sum(x => x.UsableBeds);
        var sumOccupiedBeds = rows.Sum(x => x.OccupiedBeds);

        var totalRow = new BuildingSummaryRowDto(
            BuildingId: null,
            BuildingCode: "TOTAL",
            BuildingName: "Total",
            TotalRooms: sumTotalRooms,
            TotalBeds: sumTotalBeds,
            UsableBeds: sumUsableBeds,
            OccupiedBeds: sumOccupiedBeds,
            OccupancyRate: ReportCalculations.CalculateOccupancyRate(sumOccupiedBeds, sumUsableBeds),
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
                roomIds.Contains(c.Bed.RoomId) &&
                c.Status == ContractStatus.Active &&
                c.StartDate <= targetMonthEnd &&
                c.EndDate >= targetMonth)
            .Select(c => c.Bed.RoomId)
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

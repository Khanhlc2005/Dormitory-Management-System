using System.Globalization;
using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Service.Services;

public sealed class ReportService(AppDbContext db) : IReportService
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(DashboardQuery query, CancellationToken ct = default)
    {
        var range = ParseRange(query);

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
            Beds: new BedStatusSummaryDto(totalBeds, usableBeds, occupiedBeds, availableBeds, maintenanceBeds),
            // Cac chi so Billing mac dinh 0 cho den khi module Billing (M2) merge vao AppDbContext.
            Revenue: 0m,
            TotalBilled: 0m,
            OutstandingCharges: 0m,
            OverdueInvoiceCount: 0,
            OverdueAmount: 0m,
            ElectricityKwh: 0m,
            WaterM3: 0m,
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
            var bBeds = beds.Where(x => x.BuildingId == b.Id).ToList();
            var totalBeds = bBeds.Count;
            var usableBeds = bBeds.Count(x => x.Status != BedStatus.Maintenance);
            var occupiedBeds = bBeds.Count(x => x.Status != BedStatus.Maintenance && occupiedBedSet.Contains(x.Id));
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
                ElectricityKwh: 0m,
                WaterM3: 0m,
                BilledAmount: 0m,
                Revenue: 0m,
                OutstandingAmount: 0m,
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
            BuildingName: "Tổng cộng",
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

        if (query.BuildingId.HasValue)
            repairsQuery = repairsQuery.Where(r => r.Room.BuildingId == query.BuildingId.Value);

        var repairs = await repairsQuery
            .Select(r => new { r.CreatedAt, r.CompletedAt, r.Status })
            .ToListAsync(ct);

        var points = new List<MonthlyReportPointDto>();
        var cursor = range.FromMonth;
        while (cursor <= range.ToMonth)
        {
            var mStartUtc = DateTime.SpecifyKind(cursor.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-7);
            var mEndUtc = DateTime.SpecifyKind(cursor.AddMonths(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-7);

            var newCount = repairs.Count(r => r.CreatedAt >= mStartUtc && r.CreatedAt < mEndUtc);
            var completedCount = repairs.Count(r =>
                r.Status == RepairStatus.Completed &&
                r.CompletedAt.HasValue &&
                r.CompletedAt.Value >= mStartUtc &&
                r.CompletedAt.Value < mEndUtc);

            points.Add(new MonthlyReportPointDto(
                Month: cursor.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                BilledAmount: 0m,
                CollectedAmount: 0m,
                ElectricityKwh: 0m,
                WaterM3: 0m,
                NewRepairs: newCount,
                CompletedRepairs: completedCount));

            cursor = cursor.AddMonths(1);
        }

        return points;
    }

    public Task<IReadOnlyList<AbnormalUsageDto>> GetAbnormalUsageAsync(DashboardQuery query, CancellationToken ct = default)
    {
        // Validate tham so ngay/utilityType de bao dam nhat quan API.
        _ = ParseRange(query);
        if (!string.IsNullOrWhiteSpace(query.UtilityType) &&
            !query.UtilityType.Equals("Electricity", StringComparison.OrdinalIgnoreCase) &&
            !query.UtilityType.Equals("Water", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("UtilityType chỉ chấp nhận 'Electricity' hoặc 'Water'.");
        }

        // Bang UtilityReadings thuoc module Billing (M2) chua merge vao AppDbContext -> tra rong an toan.
        IReadOnlyList<AbnormalUsageDto> empty = [];
        return Task.FromResult(empty);
    }

    private static DateRange ParseRange(DashboardQuery query)
    {
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var defaultTo = new DateOnly(todayVn.Year, todayVn.Month, 1);
        var defaultFrom = defaultTo.AddMonths(-5);

        var fromMonth = string.IsNullOrWhiteSpace(query.From) ? defaultFrom : ParseYearMonth(query.From, "from");
        var toMonth = string.IsNullOrWhiteSpace(query.To) ? defaultTo : ParseYearMonth(query.To, "to");

        if (fromMonth > toMonth)
            throw new BadRequestException("Tham số 'from' không được lớn hơn 'to'.");

        var fromUtc = DateTime.SpecifyKind(fromMonth.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-7);
        var toUtcExclusive = DateTime.SpecifyKind(toMonth.AddMonths(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddHours(-7);

        // Ngay D de tinh Occupancy: ngay cuoi cua thang toMonth, nhung khong vuot qua hom nay neu toMonth la thang hien tai/tuong lai.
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
            throw new BadRequestException($"Tham số '{paramName}' phải có định dạng yyyy-MM (ví dụ 2026-11).");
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

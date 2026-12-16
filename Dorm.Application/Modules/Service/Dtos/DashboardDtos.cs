namespace Dorm.Application.Modules.Service.Dtos;

public class DashboardQuery
{
    /// <summary>Thang bat dau dang yyyy-MM (mac dinh: 5 thang truoc).</summary>
    public string? From { get; set; }

    /// <summary>Thang ket thuc dang yyyy-MM (mac dinh: thang hien tai theo Asia/Ho_Chi_Minh).</summary>
    public string? To { get; set; }

    public int? BuildingId { get; set; }

    /// <summary>Electricity | Water | null (tat ca).</summary>
    public string? UtilityType { get; set; }
}

/// <summary>D-98: cho o tinh theo Capacity cua phong (khong con giuong, khong con trang thai bao tri).</summary>
public record CapacitySummaryDto(
    int TotalCapacity,
    int UsableCapacity,
    int OccupiedCapacity,
    int AvailableCapacity);

public record RepairStatusSummaryDto(
    int OpenRepairs,
    int Submitted,
    int Assigned,
    int InProgress,
    int Completed,
    int Rejected,
    int Cancelled);

public record DashboardSummaryDto(
    string FromMonth,
    string ToMonth,
    DateOnly ReferenceDate,
    decimal? OccupancyRate,
    CapacitySummaryDto Capacity,
    decimal Revenue,
    decimal TotalBilled,
    decimal OutstandingCharges,
    int OverdueInvoiceCount,
    decimal OverdueAmount,
    decimal ElectricityKwh,
    decimal WaterM3,
    RepairStatusSummaryDto Repairs);

public record BuildingSummaryRowDto(
    int? BuildingId,
    string BuildingCode,
    string BuildingName,
    int TotalRooms,
    int TotalCapacity,
    int UsableCapacity,
    int OccupiedCapacity,
    decimal? OccupancyRate,
    decimal ElectricityKwh,
    decimal WaterM3,
    decimal BilledAmount,
    decimal Revenue,
    decimal OutstandingAmount,
    int OpenRepairs,
    int CompletedRepairs);

public record DashboardByBuildingDto(
    string FromMonth,
    string ToMonth,
    IReadOnlyList<BuildingSummaryRowDto> Items,
    BuildingSummaryRowDto Total);

public record MonthlyReportPointDto(
    string Month,
    decimal BilledAmount,
    decimal CollectedAmount,
    decimal ElectricityKwh,
    decimal WaterM3,
    int NewRepairs,
    int CompletedRepairs);

public record AbnormalUsageDto(
    int RoomId,
    string RoomNumber,
    string BuildingCode,
    string Month,
    string UtilityType,
    decimal Consumption,
    decimal ThreeMonthAverage,
    decimal? DeviationPercent,
    string Flag);

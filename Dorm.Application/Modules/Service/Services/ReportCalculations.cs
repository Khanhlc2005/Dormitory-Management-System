using Dorm.Infrastructure.Modules.Service.Entities;

namespace Dorm.Application.Modules.Service.Services;

/// <summary>
/// Cac ham tinh toan thuan (pure functions) cho KPI Dashboard & State Machine
/// de de kiem thu unit test va tai su dung.
/// </summary>
public static class ReportCalculations
{
    private static readonly HashSet<RepairStatus> OpenRepairStatuses =
        [RepairStatus.Submitted, RepairStatus.Assigned, RepairStatus.InProgress];

    /// <summary>
    /// Tinh ty le lap day (%). Neu so giuong kha dung = 0 thi tra null (FE hien thi "N/A", muc 8.1).
    /// </summary>
    public static decimal? CalculateOccupancyRate(int occupiedBeds, int usableBeds)
    {
        if (usableBeds <= 0) return null;
        return Math.Round((decimal)occupiedBeds / usableBeds * 100m, 1, MidpointRounding.AwayFromZero);
    }

    public static bool IsOpenRepair(RepairStatus status) => OpenRepairStatuses.Contains(status);

    public static int CountOpenRepairs(IEnumerable<RepairStatus> statuses) =>
        statuses.Count(IsOpenRepair);

    /// <summary>
    /// Phan loai tieu thu bat thuong theo muc 8.1 (High > highFactor * avg, Low < lowFactor * avg, Zero khi co nguoi o).
    /// </summary>
    public static string? ClassifyAbnormalUsage(
        decimal consumption,
        decimal? threeMonthAverage,
        bool isRoomOccupied,
        decimal highFactor = 1.5m,
        decimal lowFactor = 0.5m)
    {
        if (consumption == 0 && isRoomOccupied) return "Zero";
        if (threeMonthAverage is null || threeMonthAverage <= 0) return null;
        if (consumption > highFactor * threeMonthAverage.Value) return "High";
        if (consumption < lowFactor * threeMonthAverage.Value) return "Low";
        return null;
    }

    /// <summary>
    /// Kiem tra tinh hop le cua chuyen trang thai theo BR-37.
    /// </summary>
    public static bool CanTransition(RepairStatus from, string action) =>
        action.Trim().ToLowerInvariant() switch
        {
            "assign" => from is RepairStatus.Submitted or RepairStatus.Assigned or RepairStatus.InProgress,
            "start" => from == RepairStatus.Assigned,
            "complete" => from == RepairStatus.InProgress,
            "reject" => from == RepairStatus.Submitted,
            "cancel" => from == RepairStatus.Submitted,
            _ => false
        };
}

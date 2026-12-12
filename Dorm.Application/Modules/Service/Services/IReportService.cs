using Dorm.Application.Modules.Service.Dtos;

namespace Dorm.Application.Modules.Service.Services;

public interface IReportService
{
    Task<DashboardSummaryDto> GetSummaryAsync(DashboardQuery query, CancellationToken ct = default);
    Task<DashboardByBuildingDto> GetByBuildingAsync(DashboardQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<MonthlyReportPointDto>> GetMonthlyAsync(DashboardQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<AbnormalUsageDto>> GetAbnormalUsageAsync(DashboardQuery query, CancellationToken ct = default);
}

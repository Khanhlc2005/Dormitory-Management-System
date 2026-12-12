using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;

namespace Dorm.Application.Modules.Service.Services;

public interface IRepairService
{
    Task<PagedResult<RepairListItemDto>> ListAsync(RepairListQuery query, int userId, string role, CancellationToken ct = default);
    Task<RepairDetailDto> GetByIdAsync(int id, int userId, string role, CancellationToken ct = default);
    Task<RepairDetailDto> CreateAsync(CreateRepairRequest request, int userId, string role, CancellationToken ct = default);
    Task<RepairDetailDto> AssignAsync(int id, AssignRepairRequest request, int adminUserId, CancellationToken ct = default);
    Task<RepairDetailDto> ChangeStatusAsync(int id, ChangeRepairStatusRequest request, int userId, string role, CancellationToken ct = default);
    Task<IReadOnlyList<AssignableStaffDto>> GetAssignableStaffAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RepairRoomOptionDto>> GetAvailableRoomsAsync(int userId, string role, CancellationToken ct = default);
}

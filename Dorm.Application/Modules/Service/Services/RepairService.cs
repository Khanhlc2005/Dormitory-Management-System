using System.Linq.Expressions;
using Dorm.Application.Common;
using Dorm.Application.Modules.Service.Dtos;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Application.Modules.Service.Services;

public sealed class RepairService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    ICurrentUserAccessor currentUser,
    TimeProvider timeProvider) : IRepairService
{
    private static readonly RepairStatus[] OpenStatuses =
        [RepairStatus.Submitted, RepairStatus.Assigned, RepairStatus.InProgress];

    private static readonly RepairStatus[] ClosedStatuses =
        [RepairStatus.Completed, RepairStatus.Rejected, RepairStatus.Cancelled];

    private static readonly Dictionary<string, Expression<Func<MaintenanceRequest, object>>> SortMap =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["createdAt"] = r => r.CreatedAt,
            ["requestNo"] = r => r.RequestNo,
            ["status"] = r => r.Status,
            ["title"] = r => r.Title,
        };

    public async Task<PagedResult<RepairListItemDto>> ListAsync(
        RepairListQuery query,
        int userId,
        string role,
        CancellationToken ct = default)
    {
        IQueryable<MaintenanceRequest> q = db.MaintenanceRequests.AsNoTracking();

        // Phan quyen du lieu theo role (BR-38, muc 4 & 9).
        if (role == Roles.Resident)
        {
            q = q.Where(r => r.Resident != null && r.Resident.UserId == userId);
        }
        else if (role == Roles.MaintenanceStaff)
        {
            q = q.Where(r => r.Assignments.Any(a => a.IsCurrent && a.StaffId == userId));
        }
        else if (role is not (Roles.DormitoryAdmin or Roles.Manager))
        {
            throw new ForbiddenException();
        }

        if (query.BuildingId.HasValue)
        {
            q = q.Where(r => r.Room.BuildingId == query.BuildingId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<RepairStatus>(query.Status.Trim(), ignoreCase: true, out var statusEnum))
                throw new BadRequestException($"Trạng thái '{query.Status}' không hợp lệ.");

            q = q.Where(r => r.Status == statusEnum);
        }

        if (query.OpenOnly.HasValue)
        {
            var set = query.OpenOnly.Value ? OpenStatuses : ClosedStatuses;
            q = q.Where(r => set.Contains(r.Status));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = $"%{VietnamTime.EscapeLike(query.Search.Trim())}%";
            q = q.Where(r =>
                EF.Functions.ILike(r.RequestNo, term) ||
                EF.Functions.ILike(r.Title, term) ||
                EF.Functions.ILike(r.Room.RoomNumber, term));
        }

        q = q.ApplySort(query.Sort, query.Order, SortMap, r => r.CreatedAt, defaultDescending: true);

        var projected = q.Select(r => new RepairListItemDto(
            r.Id,
            r.RequestNo,
            r.RoomId,
            r.Room.RoomNumber,
            r.Room.BuildingId,
            r.Room.Building.Code,
            r.ResidentId,
            r.Resident != null ? r.Resident.FullName : null,
            r.Title,
            r.Status.ToString(),
            r.Assignments.Where(a => a.IsCurrent).Select(a => (int?)a.StaffId).FirstOrDefault(),
            r.Assignments.Where(a => a.IsCurrent).Select(a => a.Staff.FullName).FirstOrDefault(),
            r.Assignments.Where(a => a.IsCurrent).Select(a => a.Staff.StaffCode).FirstOrDefault(),
            r.CreatedAt,
            r.CompletedAt));

        return await projected.ToPagedResultAsync(query, ct);
    }

    public async Task<RepairDetailDto> GetByIdAsync(int id, int userId, string role, CancellationToken ct = default)
    {
        var req = await LoadDetailEntityAsync(id, ct)
            ?? throw new NotFoundException("MaintenanceRequest", id);

        EnsureCanView(req, userId, role);
        return MapToDetail(req);
    }

    public async Task<RepairDetailDto> CreateAsync(
        CreateRepairRequest request,
        int userId,
        string role,
        CancellationToken ct = default)
    {
        if (role is not (Roles.DormitoryAdmin or Roles.Resident))
            throw new ForbiddenException();

        var room = await db.Rooms
            .Include(r => r.Building)
            .FirstOrDefaultAsync(r => r.Id == request.RoomId, ct)
            ?? throw new NotFoundException("Room", request.RoomId);

        if (!room.IsActive || !room.Building.IsActive)
            throw new BusinessRuleException("BR-36", "Không thể tạo yêu cầu sửa chữa cho phòng hoặc tòa nhà đã vô hiệu hóa.");

        int? residentId = null;
        if (role == Roles.Resident)
        {
            var resident = await db.Residents
                .FirstOrDefaultAsync(r => r.UserId == userId, ct)
                ?? throw new ForbiddenException("BR-36: Không tìm thấy hồ sơ cư dân của tài khoản này.");

            var today = GetTodayVietnam();
            var hasActiveContractInRoom = await db.Contracts.AnyAsync(c =>
                c.ResidentId == resident.Id &&
                c.Status == ContractStatus.Active &&
                c.StartDate <= today &&
                today <= c.EndDate &&
                c.Bed.RoomId == request.RoomId, ct);

            if (!hasActiveContractInRoom)
                throw new ForbiddenException("BR-36: Cư dân chỉ được tạo yêu cầu sửa chữa cho phòng mình đang có hợp đồng hiệu lực hôm nay.");

            residentId = resident.Id;
        }

        var now = VietnamTime.UtcNow(timeProvider);
        var requestNo = await GenerateUniqueRequestNoAsync(now, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var entity = new MaintenanceRequest
        {
            RequestNo = requestNo,
            ResidentId = residentId,
            RoomId = room.Id,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Status = RepairStatus.Submitted,
            CreatedBy = userId,
        };

        db.MaintenanceRequests.Add(entity);
        await db.SaveChangesAsync(ct);

        db.RequestStatusHistories.Add(new RequestStatusHistory
        {
            RequestId = entity.Id,
            FromStatus = null,
            ToStatus = RepairStatus.Submitted,
            ChangedBy = userId,
            ChangedAt = now,
            Note = "Tạo yêu cầu sửa chữa.",
        });
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);

        var created = await LoadDetailEntityAsync(entity.Id, ct);
        return MapToDetail(created!);
    }

    public async Task<RepairDetailDto> AssignAsync(
        int id,
        AssignRepairRequest request,
        int adminUserId,
        CancellationToken ct = default)
    {
        var entity = await db.MaintenanceRequests
            .Include(r => r.Assignments)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("MaintenanceRequest", id);

        if (entity.Status is not (RepairStatus.Submitted or RepairStatus.Assigned or RepairStatus.InProgress))
            throw new BusinessRuleException("BR-37", $"Không thể phân công yêu cầu ở trạng thái '{entity.Status}'.");

        var staff = await userManager.FindByIdAsync(request.StaffId.ToString());
        if (staff is null || !staff.IsActive || !await userManager.IsInRoleAsync(staff, Roles.MaintenanceStaff))
            throw new BusinessRuleException("BR-38", "Chỉ được giao việc cho nhân viên đang hoạt động và có role MaintenanceStaff.");

        var now = VietnamTime.UtcNow(timeProvider);
        var prevStatus = entity.Status;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        using var _ = currentUser.BeginAction("AssignRequest");

        // Tat IsCurrent cua assignment cu truoc khi chen assignment moi de tranh vi pham filtered unique index.
        var currentAssignments = entity.Assignments.Where(a => a.IsCurrent).ToList();
        if (currentAssignments.Count > 0)
        {
            foreach (var old in currentAssignments)
                old.IsCurrent = false;
            await db.SaveChangesAsync(ct);
        }

        db.Assignments.Add(new Assignment
        {
            RequestId = entity.Id,
            StaffId = staff.Id,
            AssignedBy = adminUserId,
            AssignedAt = now,
            IsCurrent = true,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
        });

        entity.Status = RepairStatus.Assigned;

        db.RequestStatusHistories.Add(new RequestStatusHistory
        {
            RequestId = entity.Id,
            FromStatus = prevStatus,
            ToStatus = RepairStatus.Assigned,
            ChangedBy = adminUserId,
            ChangedAt = now,
            Note = string.IsNullOrWhiteSpace(request.Note)
                ? $"Giao cho {staff.FullName} ({staff.StaffCode ?? staff.Email})."
                : request.Note.Trim(),
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var updated = await LoadDetailEntityAsync(entity.Id, ct);
        return MapToDetail(updated!);
    }

    public async Task<RepairDetailDto> ChangeStatusAsync(
        int id,
        ChangeRepairStatusRequest request,
        int userId,
        string role,
        CancellationToken ct = default)
    {
        var entity = await db.MaintenanceRequests
            .Include(r => r.Resident)
            .Include(r => r.Assignments)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("MaintenanceRequest", id);

        var action = request.Action.Trim().ToLowerInvariant();
        var prevStatus = entity.Status;
        var now = VietnamTime.UtcNow(timeProvider);
        RepairStatus nextStatus;
        string? historyNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();

        switch (action)
        {
            case "start":
                EnsureAssignedStaffOrAdmin(entity, userId, role);
                if (entity.Status != RepairStatus.Assigned)
                    throw new BusinessRuleException("BR-37", $"Chỉ có thể bắt đầu xử lý khi yêu cầu ở trạng thái Assigned (hiện tại: {entity.Status}).");
                nextStatus = RepairStatus.InProgress;
                break;

            case "complete":
                EnsureAssignedStaffOrAdmin(entity, userId, role);
                if (entity.Status != RepairStatus.InProgress)
                    throw new BusinessRuleException("BR-37", $"Chỉ có thể hoàn thành khi yêu cầu ở trạng thái InProgress (hiện tại: {entity.Status}).");

                var resolution = string.IsNullOrWhiteSpace(request.ResolutionNote)
                    ? request.Note
                    : request.ResolutionNote;
                if (string.IsNullOrWhiteSpace(resolution))
                    throw new BadRequestException("BR-37: Bắt buộc nhập ResolutionNote khi hoàn thành yêu cầu.");

                nextStatus = RepairStatus.Completed;
                entity.CompletedAt = now;
                entity.ResolutionNote = resolution.Trim();
                historyNote = entity.ResolutionNote;
                break;

            case "reject":
                if (role != Roles.DormitoryAdmin)
                    throw new ForbiddenException("Chỉ DormitoryAdmin mới được từ chối yêu cầu sửa chữa.");
                if (entity.Status != RepairStatus.Submitted)
                    throw new BusinessRuleException("BR-37", $"Chỉ có thể từ chối khi yêu cầu ở trạng thái Submitted (hiện tại: {entity.Status}).");
                if (string.IsNullOrWhiteSpace(historyNote))
                    throw new BadRequestException("BR-37: Bắt buộc nhập lý do (Note) khi từ chối yêu cầu.");
                nextStatus = RepairStatus.Rejected;
                break;

            case "cancel":
                if (role != Roles.Resident || entity.Resident is null || entity.Resident.UserId != userId)
                    throw new ForbiddenException("Chỉ Resident chủ đơn mới được hủy yêu cầu này.");
                if (entity.Status != RepairStatus.Submitted)
                    throw new BusinessRuleException("BR-37", $"Chỉ có thể hủy khi yêu cầu ở trạng thái Submitted (hiện tại: {entity.Status}).");
                nextStatus = RepairStatus.Cancelled;
                break;

            default:
                throw new BadRequestException($"Hành động '{request.Action}' không được hỗ trợ.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        using var _ = currentUser.BeginAction("ChangeRequestStatus");

        entity.Status = nextStatus;
        db.RequestStatusHistories.Add(new RequestStatusHistory
        {
            RequestId = entity.Id,
            FromStatus = prevStatus,
            ToStatus = nextStatus,
            ChangedBy = userId,
            ChangedAt = now,
            Note = historyNote,
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var updated = await LoadDetailEntityAsync(entity.Id, ct);
        return MapToDetail(updated!);
    }

    public async Task<IReadOnlyList<AssignableStaffDto>> GetAssignableStaffAsync(CancellationToken ct = default)
    {
        var staffUsers = await userManager.GetUsersInRoleAsync(Roles.MaintenanceStaff);
        var activeStaff = staffUsers.Where(u => u.IsActive).OrderBy(u => u.FullName).ToList();
        var staffIds = activeStaff.Select(u => u.Id).ToList();

        var openCounts = staffIds.Count == 0
            ? new Dictionary<int, int>()
            : await db.Assignments
                .AsNoTracking()
                .Where(a => a.IsCurrent && staffIds.Contains(a.StaffId) && OpenStatuses.Contains(a.Request.Status))
                .GroupBy(a => a.StaffId)
                .Select(g => new { StaffId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.StaffId, x => x.Count, ct);

        return activeStaff
            .Select(u => new AssignableStaffDto(
                u.Id,
                u.FullName,
                u.StaffCode,
                u.Email ?? string.Empty,
                openCounts.GetValueOrDefault(u.Id, 0)))
            .ToList();
    }

    public async Task<IReadOnlyList<RepairRoomOptionDto>> GetAvailableRoomsAsync(int userId, string role, CancellationToken ct = default)
    {
        if (role == Roles.Resident)
        {
            var today = GetTodayVietnam();
            return await db.Contracts
                .AsNoTracking()
                .Where(c =>
                    c.Resident.UserId == userId &&
                    c.Status == ContractStatus.Active &&
                    c.StartDate <= today &&
                    today <= c.EndDate &&
                    c.Bed.Room.IsActive &&
                    c.Bed.Room.Building.IsActive)
                .Select(c => new RepairRoomOptionDto(
                    c.Bed.Room.Id,
                    c.Bed.Room.RoomNumber,
                    c.Bed.Room.BuildingId,
                    c.Bed.Room.Building.Code,
                    c.Bed.Room.Building.Name))
                .Distinct()
                .ToListAsync(ct);
        }

        if (role == Roles.DormitoryAdmin)
        {
            return await db.Rooms
                .AsNoTracking()
                .Where(r => r.IsActive && r.Building.IsActive)
                .OrderBy(r => r.Building.Code)
                .ThenBy(r => r.RoomNumber)
                .Select(r => new RepairRoomOptionDto(
                    r.Id,
                    r.RoomNumber,
                    r.BuildingId,
                    r.Building.Code,
                    r.Building.Name))
                .ToListAsync(ct);
        }

        throw new ForbiddenException();
    }

    private static void EnsureCanView(MaintenanceRequest req, int userId, string role)
    {
        if (role is Roles.DormitoryAdmin or Roles.Manager) return;

        if (role == Roles.Resident)
        {
            if (req.Resident is null || req.Resident.UserId != userId)
                throw new ForbiddenException("Bạn không có quyền xem yêu cầu sửa chữa của người khác.");
            return;
        }

        if (role == Roles.MaintenanceStaff)
        {
            var isAssigned = req.Assignments.Any(a => a.IsCurrent && a.StaffId == userId);
            if (!isAssigned)
                throw new ForbiddenException("BR-38: Nhân viên bảo trì chỉ được xem yêu cầu đang được giao cho mình.");
            return;
        }

        throw new ForbiddenException();
    }

    private static void EnsureAssignedStaffOrAdmin(MaintenanceRequest req, int userId, string role)
    {
        if (role == Roles.DormitoryAdmin) return;

        if (role == Roles.MaintenanceStaff)
        {
            var isAssigned = req.Assignments.Any(a => a.IsCurrent && a.StaffId == userId);
            if (!isAssigned)
                throw new ForbiddenException("BR-38: Nhân viên bảo trì chỉ được cập nhật yêu cầu đang được giao cho mình.");
            return;
        }

        throw new ForbiddenException();
    }

    private Task<MaintenanceRequest?> LoadDetailEntityAsync(int id, CancellationToken ct) =>
        db.MaintenanceRequests
            .AsNoTracking()
            .Include(r => r.Room).ThenInclude(rm => rm.Building)
            .Include(r => r.Resident)
            .Include(r => r.CreatedByUser)
            .Include(r => r.Assignments).ThenInclude(a => a.Staff)
            .Include(r => r.Assignments).ThenInclude(a => a.AssignedByUser)
            .Include(r => r.StatusHistories).ThenInclude(h => h.ChangedByUser)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    private static RepairDetailDto MapToDetail(MaintenanceRequest r)
    {
        var currentAssign = r.Assignments
            .Where(a => a.IsCurrent)
            .Select(a => new RepairAssignmentDto(
                a.Id,
                a.StaffId,
                a.Staff.FullName,
                a.Staff.StaffCode,
                a.AssignedBy,
                a.AssignedByUser.FullName,
                a.AssignedAt,
                a.IsCurrent,
                a.Note))
            .FirstOrDefault();

        var history = r.StatusHistories
            .OrderBy(h => h.ChangedAt)
            .ThenBy(h => h.Id)
            .Select(h => new RepairStatusHistoryDto(
                h.Id,
                h.FromStatus?.ToString(),
                h.ToStatus.ToString(),
                h.ChangedBy,
                h.ChangedByUser.FullName,
                h.ChangedAt,
                h.Note))
            .ToList();

        return new RepairDetailDto(
            r.Id,
            r.RequestNo,
            r.RoomId,
            r.Room.RoomNumber,
            r.Room.BuildingId,
            r.Room.Building.Code,
            r.ResidentId,
            r.Resident?.FullName,
            r.Title,
            r.Description,
            r.Status.ToString(),
            r.CreatedBy,
            r.CreatedByUser.FullName,
            r.CreatedAt,
            r.UpdatedAt,
            r.CompletedAt,
            r.ResolutionNote,
            currentAssign,
            history);
    }

    private async Task<string> GenerateUniqueRequestNoAsync(DateTime utcNow, CancellationToken ct)
    {
        var datePrefix = TimeZoneInfo.ConvertTimeFromUtc(utcNow, VietnamTime.Zone).ToString("yyyyMMdd");
        for (var i = 0; i < 10; i++)
        {
            var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            var candidate = $"REQ-{datePrefix}-{suffix}";
            if (!await db.MaintenanceRequests.AnyAsync(r => r.RequestNo == candidate, ct))
                return candidate;
        }

        return $"REQ-{datePrefix}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
    }

    private DateOnly GetTodayVietnam() => VietnamTime.Today(timeProvider);
}

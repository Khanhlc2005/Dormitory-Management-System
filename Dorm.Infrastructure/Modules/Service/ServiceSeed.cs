using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service.Entities;
using Dorm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dorm.Infrastructure.Modules.Service;

/// <summary>
/// Seed du lieu mau cho module Service (du 6 trang thai MaintenanceRequest, Assignment,
/// RequestStatusHistory va AuditLog). Chay idempotent khi Seed:Enabled = true.
/// Khong tu tao du lieu Housing (Building/Room/Resident/Contract) cua M1; chi seed Repairs
/// khi da co san Room & Resident tu HousingSeed.
/// </summary>
public static class ServiceSeed
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var config = services.GetRequiredService<IConfiguration>();
        if (!config.GetValue<bool>("Seed:Enabled")) return;

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("ServiceSeed");
        var db = services.GetRequiredService<AppDbContext>();

        if (await db.MaintenanceRequests.AnyAsync())
            return;

        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var admin = await userManager.FindByEmailAsync("admin@dorm.test");
        var staff = await userManager.FindByEmailAsync("staff@dorm.test");
        var residentUser = await userManager.FindByEmailAsync("resident@dorm.test");

        if (admin is null || staff is null || residentUser is null)
        {
            logger.LogWarning("Chua co user demo tu AccessSeed; bo qua ServiceSeed.");
            return;
        }

        var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == residentUser.Id);
        if (resident is null)
        {
            logger.LogInformation("Chua co ho so Resident cua resident@dorm.test; bo qua ServiceSeed.");
            return;
        }

        // Lay phong tu Contract dang Active phu len hom nay (gio Asia/Ho_Chi_Minh) cua chinh Resident demo (BR-36).
        var timeProvider = services.GetService<TimeProvider>() ?? TimeProvider.System;
        var today = GetTodayVietnam(timeProvider);
        var room = await db.Contracts
            .Where(c =>
                c.ResidentId == resident.Id &&
                c.Status == ContractStatus.Active &&
                c.StartDate <= today &&
                today <= c.EndDate &&
                c.Bed.Room.IsActive &&
                c.Bed.Room.Building.IsActive)
            .Select(c => c.Bed.Room)
            .FirstOrDefaultAsync();

        if (room is null)
        {
            logger.LogInformation("Resident demo chua co hop dong Active phu len hom nay; bo qua ServiceSeed.");
            return;
        }

        var baseTime = DateTime.UtcNow.AddDays(-5);

        // 6 MaintenanceRequest o du 6 trang thai: Submitted, Assigned, InProgress, Completed, Rejected, Cancelled
        var reqSubmitted = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0001",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Bóng đèn hành lang bị nhấp nháy",
            Description = "Đèn gần cửa phòng nhấp nháy liên tục từ tối qua.",
            Status = RepairStatus.Submitted,
            CreatedBy = residentUser.Id,
        };

        var reqAssigned = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0002",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Quạt trần kêu to khi bật số 3",
            Description = "Quạt trần rung và phát tiếng ồn lớn ở mức gió cao.",
            Status = RepairStatus.Assigned,
            CreatedBy = residentUser.Id,
        };

        var reqInProgress = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0003",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Vòi nước lavabo bị rò rỉ",
            Description = "Nước nhỏ giọt liên tục ngay cả khi đã khóa van.",
            Status = RepairStatus.InProgress,
            CreatedBy = residentUser.Id,
        };

        var reqCompleted = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0004",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Ổ cắm điện góc giường bị lỏng",
            Description = "Ổ cắm gần giường 1 không giữ được phích cắm.",
            Status = RepairStatus.Completed,
            CreatedBy = residentUser.Id,
            CompletedAt = baseTime.AddDays(2),
            ResolutionNote = "Đã thay mới ổ cắm âm tường 3 chấu và kiểm tra an toàn điện.",
        };

        var reqRejected = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0005",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Đề nghị lắp thêm điều hòa mới",
            Description = "Muốn nâng cấp máy lạnh công suất lớn hơn.",
            Status = RepairStatus.Rejected,
            CreatedBy = residentUser.Id,
        };

        var reqCancelled = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0006",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Khóa cửa phòng bị kẹt nhẹ",
            Description = "Khóa hơi rít khi vặn chìa (đã tự tra dầu và hoạt động bình thường).",
            Status = RepairStatus.Cancelled,
            CreatedBy = residentUser.Id,
        };

        db.MaintenanceRequests.AddRange(reqSubmitted, reqAssigned, reqInProgress, reqCompleted, reqRejected, reqCancelled);
        await db.SaveChangesAsync();

        db.Assignments.AddRange(
            new Assignment
            {
                RequestId = reqAssigned.Id,
                StaffId = staff.Id,
                AssignedBy = admin.Id,
                AssignedAt = baseTime.AddHours(3),
                IsCurrent = true,
                Note = "Kiểm tra trục quạt trong chiều nay.",
            },
            new Assignment
            {
                RequestId = reqInProgress.Id,
                StaffId = staff.Id,
                AssignedBy = admin.Id,
                AssignedAt = baseTime.AddHours(4),
                IsCurrent = true,
                Note = "Mang theo gioăng cao su thay thế.",
            },
            new Assignment
            {
                RequestId = reqCompleted.Id,
                StaffId = staff.Id,
                AssignedBy = admin.Id,
                AssignedAt = baseTime.AddHours(2),
                IsCurrent = true,
                Note = "Ưu tiên xử lý an toàn điện.",
            });

        db.RequestStatusHistories.AddRange(
            new RequestStatusHistory { RequestId = reqSubmitted.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqAssigned.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqAssigned.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Assigned, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(3), Note = "Giao cho Demo Staff." },
            new RequestStatusHistory { RequestId = reqInProgress.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqInProgress.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Assigned, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(4), Note = "Giao cho Demo Staff." },
            new RequestStatusHistory { RequestId = reqInProgress.Id, FromStatus = RepairStatus.Assigned, ToStatus = RepairStatus.InProgress, ChangedBy = staff.Id, ChangedAt = baseTime.AddHours(6), Note = "Đang tháo van nước để thay gioăng." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Assigned, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(2), Note = "Giao cho Demo Staff." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = RepairStatus.Assigned, ToStatus = RepairStatus.InProgress, ChangedBy = staff.Id, ChangedAt = baseTime.AddDays(1), Note = "Bắt đầu thay ổ cắm." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = RepairStatus.InProgress, ToStatus = RepairStatus.Completed, ChangedBy = staff.Id, ChangedAt = baseTime.AddDays(2), Note = reqCompleted.ResolutionNote },
            new RequestStatusHistory { RequestId = reqRejected.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqRejected.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Rejected, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(5), Note = "Không thuộc hạng mục bảo trì sửa chữa định kỳ." },
            new RequestStatusHistory { RequestId = reqCancelled.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqCancelled.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Cancelled, ChangedBy = residentUser.Id, ChangedAt = baseTime.AddHours(1), Note = "Cư dân tự hủy vì đã xử lý được." });

        db.AuditLogs.AddRange(
            new AuditLog
            {
                UserId = admin.Id,
                Action = "AssignRequest",
                EntityName = nameof(MaintenanceRequest),
                EntityId = reqAssigned.Id.ToString(),
                OldValues = "{\"Status\":\"Submitted\"}",
                NewValues = "{\"Status\":\"Assigned\"}",
                Timestamp = baseTime.AddHours(3),
                IpAddress = "127.0.0.1",
            },
            new AuditLog
            {
                UserId = staff.Id,
                Action = "ChangeRequestStatus",
                EntityName = nameof(MaintenanceRequest),
                EntityId = reqCompleted.Id.ToString(),
                OldValues = "{\"Status\":\"InProgress\"}",
                NewValues = "{\"Status\":\"Completed\"}",
                Timestamp = baseTime.AddDays(2),
                IpAddress = "127.0.0.1",
            });

        await db.SaveChangesAsync();
    }

    private static DateOnly GetTodayVietnam(TimeProvider timeProvider)
    {
        TimeZoneInfo? tz = null;
        foreach (var id in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(id); break; }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        var vnNow = tz is not null
            ? TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), tz).DateTime
            : timeProvider.GetUtcNow().UtcDateTime.AddHours(7);
        return DateOnly.FromDateTime(vnNow);
    }
}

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

        // Dam bao co it nhat 1 Building/Room/Bed/Resident/Contract neu HousingSeed chua chay.
        var room = await db.Rooms.Include(r => r.Building).FirstOrDefaultAsync(r => r.IsActive);
        if (room is null)
        {
            var building = await db.Buildings.FirstOrDefaultAsync(b => b.Code == "A");
            if (building is null)
            {
                building = new Building { Code = "A", Name = "Hoa Sen Hall", Address = "Khu A - KTX", IsActive = true };
                db.Buildings.Add(building);
                await db.SaveChangesAsync();
            }

            room = new Room
            {
                BuildingId = building.Id,
                RoomNumber = "A101",
                Floor = 1,
                Capacity = 4,
                MonthlyRentPerBed = 1_200_000m,
                IsActive = true,
            };
            db.Rooms.Add(room);
            await db.SaveChangesAsync();

            var bed = new Bed { RoomId = room.Id, BedCode = "A101-1", Status = BedStatus.Available };
            db.Beds.Add(bed);
            await db.SaveChangesAsync();
        }

        var resident = await db.Residents.FirstOrDefaultAsync(r => r.UserId == residentUser.Id);
        if (resident is null)
        {
            resident = new Resident
            {
                UserId = residentUser.Id,
                StudentCode = "SV0001",
                FullName = residentUser.FullName,
                DateOfBirth = new DateOnly(2005, 5, 15),
                Phone = "0901234567",
                Email = residentUser.Email!,
                Status = ResidentStatus.Approved,
                ReviewedBy = admin.Id,
                ReviewedAt = DateTime.UtcNow.AddDays(-30),
                ReviewNote = "Auto-approved demo resident",
            };
            db.Residents.Add(resident);
            await db.SaveChangesAsync();

            var bed = await db.Beds.FirstOrDefaultAsync(b => b.RoomId == room.Id);
            if (bed is not null && !await db.Contracts.AnyAsync(c => c.ResidentId == resident.Id))
            {
                var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
                db.Contracts.Add(new Contract
                {
                    ResidentId = resident.Id,
                    BedId = bed.Id,
                    StartDate = today.AddMonths(-2),
                    EndDate = today.AddMonths(4),
                    MonthlyRent = room.MonthlyRentPerBed,
                    Status = ContractStatus.Active,
                });
                await db.SaveChangesAsync();
            }
        }

        var baseTime = DateTime.UtcNow.AddDays(-5);

        // 6 MaintenanceRequest o du 6 trang thai: Submitted, Assigned, InProgress, Completed, Rejected, Cancelled
        var reqSubmitted = new MaintenanceRequest
        {
            RequestNo = "REQ-20261201-0001",
            ResidentId = resident.Id,
            RoomId = room.Id,
            Title = "Bóng đèn hành lang bị nhấp nháy",
            Description = "Đèn gần cửa phòng A101 nhấp nháy liên tục từ tối qua.",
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

        // Assignments cho cac don da duoc giao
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

        // RequestStatusHistories khop lich su tung don
        db.RequestStatusHistories.AddRange(
            // 1. Submitted
            new RequestStatusHistory { RequestId = reqSubmitted.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            // 2. Assigned
            new RequestStatusHistory { RequestId = reqAssigned.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqAssigned.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Assigned, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(3), Note = "Giao cho Demo Staff." },
            // 3. InProgress
            new RequestStatusHistory { RequestId = reqInProgress.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqInProgress.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Assigned, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(4), Note = "Giao cho Demo Staff." },
            new RequestStatusHistory { RequestId = reqInProgress.Id, FromStatus = RepairStatus.Assigned, ToStatus = RepairStatus.InProgress, ChangedBy = staff.Id, ChangedAt = baseTime.AddHours(6), Note = "Đang tháo van nước để thay gioăng." },
            // 4. Completed
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Assigned, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(2), Note = "Giao cho Demo Staff." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = RepairStatus.Assigned, ToStatus = RepairStatus.InProgress, ChangedBy = staff.Id, ChangedAt = baseTime.AddDays(1), Note = "Bắt đầu thay ổ cắm." },
            new RequestStatusHistory { RequestId = reqCompleted.Id, FromStatus = RepairStatus.InProgress, ToStatus = RepairStatus.Completed, ChangedBy = staff.Id, ChangedAt = baseTime.AddDays(2), Note = reqCompleted.ResolutionNote },
            // 5. Rejected
            new RequestStatusHistory { RequestId = reqRejected.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqRejected.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Rejected, ChangedBy = admin.Id, ChangedAt = baseTime.AddHours(5), Note = "Không thuộc hạng mục bảo trì sửa chữa định kỳ." },
            // 6. Cancelled
            new RequestStatusHistory { RequestId = reqCancelled.Id, FromStatus = null, ToStatus = RepairStatus.Submitted, ChangedBy = residentUser.Id, ChangedAt = baseTime, Note = "Tạo yêu cầu sửa chữa." },
            new RequestStatusHistory { RequestId = reqCancelled.Id, FromStatus = RepairStatus.Submitted, ToStatus = RepairStatus.Cancelled, ChangedBy = residentUser.Id, ChangedAt = baseTime.AddHours(1), Note = "Cư dân tự hủy vì đã xử lý được." });

        // AuditLog mau bo sung
        db.AuditLogs.AddRange(
            new AuditLog
            {
                UserId = admin.Id,
                Action = "ChangeRequestStatus",
                EntityName = nameof(MaintenanceRequest),
                EntityId = reqAssigned.Id.ToString(),
                OldValues = "{\"Status\":\"Submitted\"}",
                NewValues = "{\"Status\":\"Assigned\"}",
                Timestamp = baseTime.AddHours(3),
                IpAddress = "127.0.0.1",
                CreatedAt = baseTime.AddHours(3),
                UpdatedAt = baseTime.AddHours(3),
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
                CreatedAt = baseTime.AddDays(2),
                UpdatedAt = baseTime.AddDays(2),
            });

        await db.SaveChangesAsync();
    }
}

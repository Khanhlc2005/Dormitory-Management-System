# Decisions

| Mã | Quyết định | Lý do | Ngày | Liên quan | Nhóm đồng ý? |
|---|---|---|---|---|---|
| D-00 | Repo GitHub tạo lại ở định dạng SHA-1 | SHA-256 gây lỗi `mismatched algorithms` và SourceLink | 2026-12-07 | Phase 0 | — |
| D-01 | Khóa Identity là `int` (`IdentityDbContext<AppUser, AppRole, int>`) | `Resident.UserId`, `Reading.ReaderId` trỏ tới user | 2026-12-07 | Giả định 1 | Chờ họp D1 |
| D-02 | Role: DormitoryAdmin, Resident, MaintenanceStaff, FinanceOfficer, Manager | Phải khớp M2, M3 | 2026-12-07 | Giả định 2 | Chờ họp D1 |
| D-03 | Hợp đồng được phép có StartDate trong quá khứ | Seed và demo dữ liệu từ 06/2026 | 2026-12-07 | Giả định 3 | Chờ |
| D-04 | "Tối đa 12 tháng": `EndDate <= StartDate.AddMonths(12)` | BR-13 | 2026-12-07 | Giả định 4 | Chờ |
| D-05 | DELETE Building/Room/Bed: không phụ thuộc → xóa cứng; có phụ thuộc → `IsActive=false` (Building/Room, BR-05) hoặc 409 (Bed) | An toàn dữ liệu nghiệp vụ | 2026-12-07 | Giả định 5 | Chờ |
| D-06 | Không có endpoint sửa hợp đồng, chỉ Terminate | BR-16 thỏa bằng thiết kế | 2026-12-07 | Giả định 6 | Chờ |
| D-07 | `GET /api/rooms/{roomId}/beds` nhận `from`, `to`, trả `isAvailable` | Tham số của endpoint có sẵn | 2026-12-07 | Giả định 7 | Chờ |
| D-08 | Mật khẩu 5 user demo lấy từ `Seed:DemoPassword`; thiếu thì không seed | Không hardcode secret | 2026-12-07 | Giả định 8 | — |
| D-09 | Dùng Swashbuckle 11 thay `Microsoft.AspNetCore.OpenApi` | Cần Swagger UI có nút Authorize JWT; hai package xung đột `Microsoft.OpenApi` (NU1107) | 2026-12-07 | Phase 1 | Chờ M3 (Shared kit) |
| D-10 | Bản tạm `PagedResult<T>`/`ListQuery` ở `Application/Modules/Housing/_Temp`; Swagger/CORS/exception handler tối thiểu trong `Program.cs` (đánh dấu `TODO(M3-shared)`) | M3 chưa merge Shared kit | 2026-12-07 | Phase 1 | Thay khi M3 merge |
| D-11 | `DesignTimeDbContextFactory` đọc connection string từ user-secrets của Dorm.Api hoặc biến môi trường | `dotnet ef` không phải dựng cả host (cần Jwt:Key) | 2026-12-07 | Phase 1 | — |
| D-12 | `docs/` nằm trong `.gitignore`, gỡ khỏi repo GitHub | Yêu cầu của chủ repo: tài liệu không đưa lên repo chung | 2026-12-07 | Phase 1 | — |
| D-13 | Email Resident unique (BR-10); Phase 1 chỉ có Login, Register trả 501 (làm ở Phase 5) | Theo phase plan | 2026-12-07 | Phase 1 | — |
| D-14 | Test cần Docker dùng `[DockerFact]`: bỏ qua trên máy không có Docker, luôn chạy khi `CI=true` | Máy local chưa cài Docker; CI Ubuntu có sẵn | 2026-12-07 | Phase 1 | — |

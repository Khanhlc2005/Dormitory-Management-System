# 04 — AI Output Evaluation (M3: Khánh Vũ)

> Tài liệu này tổng hợp đánh giá chất lượng đầu ra của AI và liệt kê rõ **≥3 trường hợp cụ thể đã sửa đổi hoặc từ chối gợi ý của AI** trong quá trình thực hiện module **Service & Insight (M3)** — đáp ứng yêu cầu bắt buộc ở mục 1 & mục 14 của `ke_hoach.md`.

---

## 1. Các trường hợp đã SỬA hoặc TỪ CHỐI gợi ý của AI

### Trường hợp 1 — Từ chối giao diện `LoginPage.tsx` đơn giản, yêu cầu dựng lại đúng layout split-screen (Chặng 4)
- **Đề xuất ban đầu của AI**: Tạo `LoginPage.tsx` dạng 1 thẻ `Card` căn giữa đơn giản kèm 5 nút nhỏ chọn email.
- **Lý do từ chối / điều chỉnh**: Đối chiếu trực tiếp với prototype *SSI Dormitory · Operations*, màn đăng nhập là bố cục **2 cột split-screen** (cột trái hero tối màu navy–indigo với thông điệp `3 BUILDINGS · 18 ROOMS · 72 BEDS` và 3 bước `01–03`; cột phải có tab `Sign in` / `Register as resident` và 5 thẻ Demo account dạng hàng).
- **Cách đã sửa**: Viết lại [LoginPage.tsx](../dorm-web/src/pages/LoginPage.tsx) đúng layout 2 cột split-screen, vẫn dùng React Hook Form + Zod và tuyệt đối không hardcode mật khẩu demo.

### Trường hợp 2 — Sửa xung đột `SwaggerContractTests` của M1 khi thêm route mới của M3 (Chặng 2)
- **Vấn đề phát hiện khi chạy test**: Sau khi thêm 6 route của `Repairs` và `AuditLogs`, test `SwaggerContractTests.Swagger_lists_all_25_m1_routes` bị fail vì sử dụng `BeEquivalentTo(...)` (ép Swagger chỉ được có đúng 25 route của M1).
- **Cách đã sửa**: Kiểm tra mục đích comment ở [SwaggerContractTests.cs](../Dorm.Tests/Housing/SwaggerContractTests.cs) (*"đảm bảo đủ 25 route M1"*), sửa đúng 1 dòng `BeEquivalentTo` → `Contain` để vừa giữ nguyên kiểm tra 25 route của M1, vừa cho phép M2 và M3 bổ sung route mới mà không gãy CI.

### Trường hợp 3 — Xử lý thứ tự ghi DB cho Filtered Unique Index `ix_assignments_request_current` khi Reassign (Chặng 2)
- **Rủi ro từ cách viết thông thường**: Nếu cập nhật `oldAssignment.IsCurrent = false` và `db.Assignments.Add(newAssignment)` (`IsCurrent = true`) trong cùng một lệnh `SaveChangesAsync()`, EF Core có thể sinh lệnh `INSERT` trước `UPDATE` và làm PostgreSQL báo lỗi vi phạm filtered unique index `UNIQUE ("RequestId") WHERE "IsCurrent" = true`.
- **Cách đã điều chỉnh**: Trong [RepairService.cs](../Dorm.Application/Modules/Service/Services/RepairService.cs), đặt thao tác reassign trong transaction rõ ràng, gọi `await db.SaveChangesAsync(ct)` để tắt `IsCurrent = false` của bản ghi cũ **trước khi** chèn bản ghi `Assignment` mới, đảm bảo toàn vẹn dữ liệu 100%.

### Trường hợp 4 — Thiết kế 2 pha cho `AuditSaveChangesInterceptor` & tách `ICurrentUserAccessor` (Chặng 1)
- **Vấn đề cần tránh**:
  1. Nếu đưa `IHttpContextAccessor` trực tiếp vào `Dorm.Infrastructure`, project Infrastructure sẽ phụ thuộc nặng vào ASP.NET Core và khó unit test.
  2. Nếu ghi `AuditLog` ngay trong `SavingChanges` cho entity `Added`, khóa chính `Id` sinh bởi PostgreSQL identity vẫn là giá trị tạm (`IsTemporary = true`), dẫn đến `EntityId` bị sai (số âm).
- **Cách đã điều chỉnh**: Tạo interface [ICurrentUserAccessor.cs](../Dorm.Infrastructure/Common/ICurrentUserAccessor.cs) (triển khai bằng `HttpCurrentUserAccessor` ở `Dorm.Api`), và cài đặt cơ chế 2 pha `SavingChanges` + `SavedChanges` có cờ chống đệ quy trong [AuditSaveChangesInterceptor.cs](../Dorm.Infrastructure/Persistence/AuditSaveChangesInterceptor.cs) kèm bộ lọc xóa bỏ mọi trường nhạy cảm (`password`, `token`, `secret`, `hash`, `securitystamp`, `concurrencystamp`) và chặn sửa/xóa `AuditLog` theo `BR-41`.

### Trường hợp 5 — Bổ sung cấu hình `AbnormalUsage:High/Low` & sửa cảnh báo AntD v6 qua đợt Audit (Chặng 5)
- **Phát hiện khi audit so với `ke_hoach.md` và console trình duyệt**:
  1. `ke_hoach.md` mục 8.1 quy định hệ số `1.5` / `0.5` phải đặt trong `appsettings.json` (`AbnormalUsage:High/Low`), nhưng đợt code đầu mới đặt làm giá trị mặc định trong `ReportCalculations.cs` mà chưa khai báo trong `appsettings.json`.
  2. Chrome console ghi nhận cảnh báo Ant Design v6: `destroyOnClose is deprecated. Please use destroyOnHidden instead`.
- **Cách đã sửa**: Thêm section `"AbnormalUsage": { "High": 1.5, "Low": 0.5 }` vào [appsettings.json](../Dorm.Api/appsettings.json) và chuyển sang `destroyOnHidden` ở `ConfirmModal.tsx` & `CreateRepairModal.tsx`.

### Trường hợp 6 — Sửa lỗi kiểu literal `[InlineData]` trong `ServiceUnitTests.cs` (Chặng 3)
- **Lỗi gặp phải**: 4/66 test bị fail với `System.ArgumentException: Object of type 'System.Int32' cannot be converted to type 'System.Nullable<System.Double>'` do truyền literal `100` thay vì `100.0`.
- **Cách đã sửa**: Đổi literal sang `100.0` trong [ServiceUnitTests.cs](../Dorm.Tests/Service/ServiceUnitTests.cs), đạt 66/66 test pass.

---

## 2. Đánh giá tổng quan về hỗ trợ của AI
- **Điểm mạnh**: Tăng tốc đáng kể các phần boilerplate (DTOs, EF configurations, Ant Design tables/drawers, unit/integration test matrix).
- **Điểm cần con người kiểm soát chặt**:
  - Đối chiếu trực tiếp với giao diện thiết kế (không để AI tự suy diễn layout).
  - Rà soát ràng buộc CSDL đặc thù của PostgreSQL (filtered unique index, identity PK, `jsonb`, múi giờ `Asia/Ho_Chi_Minh` → UTC).
  - Kiểm tra ranh giới sở hữu thư mục (`CODEOWNERS`), khả năng không phá vỡ test của thành viên khác, và quy tắc không lộ secret (`gitleaks`).

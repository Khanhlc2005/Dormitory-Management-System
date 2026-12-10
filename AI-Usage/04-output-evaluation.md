# 04 – Output evaluation

Đánh giá đầu ra của AI: đúng chỗ nào, sai chỗ nào, đã xử lý thế nào.

## M2 – Tiến

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|
| AI-007 | SRS UC09–UC14 | Phần BR-26..28, 32..34 là AI đoán | Đối chiếu file kế hoạch (AI-040), cập nhật theo kế hoạch |
| AI-014 | Code Tariff theo mẫu giảng viên (SQL Server, DataAnnotations, logic trong controller) | Không khớp quy ước nhóm (PostgreSQL, FluentValidation, Service, Roles.cs) | Bỏ, viết lại ở AI-022 |
| AI-018 | Đặt entity trong project Domain | Sai: repo không có project Domain | Sửa sau khi đọc repo (AI-021) |
| AI-022 | Code UC08 Tariff | Build và test đạt; review (AI-038) chỉ ra: validator UtilityType dùng Enum.TryParse nhận "5"; EffectiveFrom quá khứ không bị chặn; thiếu trường Unit; có AuditLog của M3 | Đang sửa ở PR sau |
| AI-026 | Đề nghị viết lại câu chữ prompt gốc | AI từ chối vì log phải nguyên văn | Giữ nguyên văn, thêm cột diễn giải |

## M1 – Khánh Bùi

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|

## M3 – Khánh Vũ

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|
| AI-M3-002 | Đề xuất đặt `IHttpContextAccessor` và ghi `AuditLog` 1 pha trong `Infrastructure` | Phụ thuộc ASP.NET Core và sai PK tự sinh khi `Added` | Tách `ICurrentUserAccessor`, cài cơ chế 2 pha `SavingChanges`/`SavedChanges`, chặn sửa `AuditLog` (`BR-41`) |
| AI-M3-003 | `SwaggerContractTests` của M1 fail khi thêm route mới của M3 | Test cũ dùng `BeEquivalentTo` khóa cứng 25 route | Đổi 1 dòng sang `Contain` để giữ test 25 route M1 mà vẫn mở rộng được M2/M3 |
| AI-M3-003 | Reassign `Assignment` trong cùng 1 `SaveChangesAsync` | Có thể vi phạm filtered unique index `IsCurrent = true` | Flush `old.IsCurrent = false` trước khi chèn bản ghi mới trong transaction |
| AI-M3-004 | Literal `100` trong `[InlineData]` của `ServiceUnitTests` | Fail runtime conversion sang `double?` | Đổi sang `100.0`, đạt 66/66 test pass |
| AI-M3-005 | Giao diện `LoginPage.tsx` 1 card đơn giản | Lệch thiết kế prototype 2 cột split-screen | Từ chối và viết lại đúng bố cục 2 cột split-screen của `SSI Dormitory · Operations` |
| AI-M3-006 | Thiếu `AbnormalUsage:High/Low` trong `appsettings.json` & dùng `destroyOnClose` | Chưa khớp mục 8.1 `ke_hoach.md` & cảnh báo AntD v6 | Bổ sung `AbnormalUsage` vào `appsettings.json`, đổi sang `destroyOnHidden` |

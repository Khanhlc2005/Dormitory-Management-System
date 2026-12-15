# 04 – Output evaluation

Đánh giá đầu ra của AI: đúng chỗ nào, sai chỗ nào, đã xử lý thế nào.

## M2 – Tiến

| ID | Đầu ra AI | Đánh giá | Xử lý | Phát hiện bởi |
|---|---|---|---|---|
| AI-007 | SRS UC09–UC14 | Phần BR-26..28, 32..34 là AI đoán | Đối chiếu file kế hoạch (AI-040), cập nhật theo kế hoạch | Tiến (đối chiếu kế hoạch) |
| AI-014 | Code Tariff theo mẫu giảng viên (SQL Server, DataAnnotations, logic trong controller) | Không khớp quy ước nhóm (PostgreSQL, FluentValidation, Service, Roles.cs) | Bỏ, viết lại ở AI-022 | Tiến (đối chiếu repo) |
| AI-018 | Đặt entity trong project Domain | Sai: repo không có project Domain | Sửa sau khi đọc repo (AI-021) | Tiến (đọc repo) |
| AI-022 | Code UC08 Tariff | Build và test đạt; review (AI-038) chỉ ra: validator UtilityType dùng Enum.TryParse nhận "5"; EffectiveFrom quá khứ không bị chặn; thiếu trường Unit; có AuditLog của M3 | Đang sửa ở PR sau | Agent review AI (AI-038) |
| AI-026 | Đề nghị viết lại câu chữ prompt gốc | AI từ chối vì log phải nguyên văn | Giữ nguyên văn, thêm cột diễn giải | AI tự từ chối |
| AI-055 | Test và service UC08 sau review | Tiến tự review: đồng hồ test lệch ngày, sort thiếu `ThenBy(Id)`, thiếu test 409 | Sửa rồi dùng (AI-056) | Tiến tự review |
| AI-057 | XSD nháp, `staffCode` theo kế hoạch `MS[0-9]{3}` | Không khớp seed `ST001` | Đổi sang `(ST\|AD)[0-9]{3}` (D-37) | Tiến (đối chiếu AccessSeed) |
| AI-063 | UC09 Readings API | Đúng BR-19 → BR-21; sót ReadingDate tương lai và ILIKE chưa escape (M1 phát hiện) | Sửa ở AI-067 (D-60) | M1 review PR #6 |
| AI-070 | UC10 Import XML | Gán đè `ValidationFlags` làm mất kiểm `xs:unique`; test bắt được | Giữ cờ mặc định (AI-070) | Test (Tiến chạy) |
| AI-071 | Sửa review PR #8 | Test "thiếu file" gửi multipart rỗng, framework trả lỗi trước khi vào action | Sửa test (AI-071) | Test (Tiến chạy) |
| AI-073 | UC12 sinh hóa đơn | Đúng kiểm tay A101; khi chuyển nhánh AI chép trùng mục log AI-072 | Gỡ bản trùng (AI-075) | M1 review PR #11 |
| AI-074 | UC13, UC14 | `CancelAsync` không khóa dòng, có thể hủy hóa đơn vừa thanh toán | Thêm transaction + `FOR UPDATE` (AI-077) | M1 review PR #13 |
| AI-077 | `IsOverdue` dùng `Compile()` mỗi dòng | Chạy đúng nhưng tốn | Viết lại biểu thức thường (AI-079) | M1 re-review PR #13 |
| AI-081 | UC11 Export XML | Overload `ProducesResponseType(int, string)` không tồn tại (CS1503); dẫn D-81 nhưng chưa ghi DECISIONS | Sửa build (AI-081), thêm D-81 (AI-082) | Tiến (build) và M1 review PR #15 |
| AI-087 | BillingSeed | Bỏ qua kết quả service, seed lỗi có thể làm sập app, quên ghi D-89 | Kiểm `IsSuccess`, try/catch, idempotent theo bước (AI-089, AI-093) | M1 review PR #21 |
| AI-088 | Giao diện Billing | Tải XML hỏng trên Firefox/Safari; thanh toán Cash mang mã giao dịch cũ | Sửa (AI-096) | M1 review PR #24 |

## M1 – Khánh Bùi

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|
| AI-003 | Xóa `.git` rồi `git init` lại ở SHA-1 để sửa lỗi `mismatched algorithms` | Sai: chính remote GitHub là SHA-256, AI đã rút lại | Tạo lại repo GitHub ở SHA-1 (D-00) |
| AI-004 | Đăng nhập JWT, phân quyền theo role | Claim phát dạng URI dài trong khi `MapInboundClaims = false`, mọi kiểm role trả 403 (Khánh Bùi phát hiện) | Đổi sang claim ngắn (D-16), thêm test `Role_in_token_is_enforced_by_authorize_attributes` |
| AI-008 | Push hai PR chồng nhau (đề xuất ở AI-007) | Thừa vì nhánh fix nằm ngay trên nhánh Phase 02 và chưa push | Từ chối; gộp fast-forward rồi mở một PR (#5) |
| AI-011 | Buildings/Rooms/Beds API (BR-01 → BR-06) | Review PR #7 chỉ ra: quyết định ghi sai bảng, BR-04 chưa xét hợp đồng tương lai, tìm kiếm chưa escape | Sửa ở AI-013, AI-014 |
| AI-016 | Góp ý review và prompt yêu cầu giữ số D-69/D-70 | PR #8 đã merge trước và dùng hai số đó | Không giữ số cũ; đổi thành D-71/D-72 |
| AI-023 | Transaction khóa Bed rồi Resident + exclusion constraint chống trùng | Gỡ cả hai lớp thì 4 test đồng thời đỏ; giữ khóa, gỡ constraint thì xanh | Giữ cả hai lớp |
| AI-024 | `RepairService` chỉ tính hợp đồng `Active` (code M3, do M2 phát hiện khi review PR #23) | Trái D-90 | Bỏ điều kiện `Status`, thêm test (`fd893ae`) |
| AI-106 | Test theo BR do agent viết | Hai test sai ở lượt đầu (loại exception ở BR-03; kỳ vọng trái BR-07) | Phát hiện khi chạy và đã sửa |

## M3 – Khánh Vũ

| ID | Đầu ra AI | Đánh giá | Xử lý |
|---|---|---|---|
| AI-M3-002 | Đề xuất đặt `IHttpContextAccessor` và ghi `AuditLog` 1 pha trong `Infrastructure` | Phụ thuộc ASP.NET Core và sai PK tự sinh khi `Added` | Tách `ICurrentUserAccessor`, cài cơ chế 2 pha `SavingChanges`/`SavedChanges`, chặn sửa `AuditLog` (`BR-41`) |
| AI-M3-003 | `SwaggerContractTests` của M1 fail khi thêm route mới của M3 | Test cũ dùng `BeEquivalentTo` khóa cứng 25 route | Đổi 1 dòng sang `Contain` để giữ test 25 route M1 mà vẫn mở rộng được M2/M3 |
| AI-M3-003 | Reassign `Assignment` trong cùng 1 `SaveChangesAsync` | Có thể vi phạm filtered unique index `IsCurrent = true` | Flush `old.IsCurrent = false` trước khi chèn bản ghi mới trong transaction |
| AI-M3-004 | Literal `100` trong `[InlineData]` của `ServiceUnitTests` | Fail runtime conversion sang `double?` | Đổi sang `100.0`, đạt 66/66 test pass |
| AI-M3-005 | Giao diện `LoginPage.tsx` 1 card đơn giản | Lệch thiết kế prototype 2 cột split-screen | Từ chối và viết lại đúng bố cục 2 cột split-screen của `SSI Dormitory · Operations` |
| AI-M3-006 | Thiếu `AbnormalUsage:High/Low` trong `appsettings.json` & dùng `destroyOnClose` | Chưa khớp mục 8.1 `ke_hoach.md` & cảnh báo AntD v6 | Bổ sung `AbnormalUsage` vào `appsettings.json`, đổi sang `destroyOnHidden` |

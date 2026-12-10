# Decisions

| Mã | Quyết định | Lý do | Ngày | Liên quan | Nhóm đồng ý? |
|---|---|---|---|---|---|
| D-00 | Repo GitHub tạo lại ở định dạng SHA-1 | SHA-256 gây lỗi `mismatched algorithms` và SourceLink | 2026-12-07 | Phase 0 | — |
| D-01 | Khóa Identity là `int` (`IdentityDbContext<AppUser, AppRole, int>`) | `Resident.UserId`, `Reading.ReaderId` trỏ tới user | 2026-12-07 | Giả định 1 | M1 chốt 2026-12-07; báo M2, M3 |
| D-02 | Role: DormitoryAdmin, Resident, MaintenanceStaff, FinanceOfficer, Manager | Phải khớp M2, M3 | 2026-12-07 | Giả định 2 | M1 chốt 2026-12-07; báo M2, M3 |
| D-03 | Hợp đồng được phép có StartDate trong quá khứ | Seed và demo dữ liệu từ 06/2026 | 2026-12-07 | Giả định 3 | M1 chốt 2026-12-07 |
| D-04 | "Tối đa 12 tháng": `EndDate <= StartDate.AddMonths(12)` | BR-13 | 2026-12-07 | Giả định 4 | M1 chốt 2026-12-07 |
| D-05 | DELETE Building/Room/Bed: không phụ thuộc → xóa cứng; có phụ thuộc → `IsActive=false` (Building/Room, BR-05) hoặc 409 (Bed) | An toàn dữ liệu nghiệp vụ | 2026-12-07 | Giả định 5 | M1 chốt 2026-12-07 |
| D-06 | Không có endpoint sửa hợp đồng, chỉ Terminate | BR-16 thỏa bằng thiết kế | 2026-12-07 | Giả định 6 | M1 chốt 2026-12-07 |
| D-07 | `GET /api/rooms/{roomId}/beds` nhận `from`, `to`, trả `isAvailable` | Tham số của endpoint có sẵn | 2026-12-07 | Giả định 7 | M1 chốt 2026-12-07 |
| D-08 | Mật khẩu 5 user demo lấy từ `Seed:DemoPassword`; thiếu thì không seed | Không hardcode secret | 2026-12-07 | Giả định 8 | — |
| D-09 | Dùng Swashbuckle 11 thay `Microsoft.AspNetCore.OpenApi` | Cần Swagger UI có nút Authorize JWT; hai package xung đột `Microsoft.OpenApi` (NU1107) | 2026-12-07 | Phase 1 | Chờ M3 (Shared kit) |
| D-10 | Bản tạm `PagedResult<T>`/`ListQuery` ở `Application/Modules/Housing/_Temp`; Swagger/CORS/exception handler tối thiểu trong `Program.cs` (đánh dấu `TODO(M3-shared)`) | M3 chưa merge Shared kit | 2026-12-07 | Phase 1 | Thay khi M3 merge |
| D-11 | `DesignTimeDbContextFactory` đọc connection string từ user-secrets của Dorm.Api hoặc biến môi trường | `dotnet ef` không phải dựng cả host (cần Jwt:Key) | 2026-12-07 | Phase 1 | — |
| D-12 | `docs/` nằm trong `.gitignore`, trừ `docs/DECISIONS.md` | Chỉ file này dùng chung để báo quyết định và việc cần làm cho cả nhóm | 2026-12-07 | Phase 1 | — |
| D-13 | Email Resident unique (BR-10); Phase 1 chỉ có Login, Register trả 501 (làm ở Phase 5) | Theo phase plan | 2026-12-07 | Phase 1 | — |
| D-14 | Test cần Docker dùng `[DockerFact]`: bỏ qua trên máy không có Docker, luôn chạy khi `CI=true` | Máy local chưa cài Docker; CI Ubuntu có sẵn | 2026-12-07 | Phase 1 | — |
| D-15 | CI quét secret bằng gitleaks 8.30.1 (`secrets.yml`), không bỏ qua `.md` | Bắt secret lỡ commit của cả nhóm | 2026-12-07 | Phase 1 | M1 chốt |
| D-16 | JWT dùng claim ngắn `sub`, `email`, `name`, `role`; đọc user id bằng `User.FindFirst("sub")` | Khớp `MapInboundClaims = false`; claim URI dài làm mọi role bị 403 | 2026-12-07 | Phase 1 | Báo M2, M3 |
| D-17 | Áp migration lên DB Azure bằng cách app tự migrate (`Database__MigrateOnStartup=true` chỉ ở Azure) | Runner GitHub không vào được Postgres Flexible Server; App Service thì vào được; hợp với 1 instance B1 | 2026-12-09 | Phase 2 | M1 chốt |
| D-18 | `StaffCode` user demo: Staff `MS001`, Admin `AD001`, thêm Staff thứ hai `staff2@dorm.test` `MS002`; mọi user demo `IsActive = true`; seed chạy lại thì điền `StaffCode` nếu đang trống | XSD của M2 bắt `Reader/@staffCode` theo `MS[0-9]{3}` hoặc `AD[0-9]{3}` và tra Reader từ `AspNetUsers.StaffCode`; Staff thứ hai để M3 demo giao lại repair | 2026-12-10 | Phase 1 (bổ sung) | Báo M2, M3 |
| D-19 | `GET /api/contracts` nhận thêm `roomId` (tùy chọn) | Trang chi tiết phòng (drill-down Building → Room) cần hợp đồng của phòng; là tham số của endpoint có sẵn, không phải endpoint mới (giống D-07) | 2026-12-10 | Phase 6, 8 | M1 chốt |
| D-20 | Azure: resource group `rg-dorm-ssi05` (region Southeast Asia, chỉ chứa metadata); App Service `dorm-api-ssi05` Linux, .NET 10, gói Basic B1, region Japan East, URL `https://dorm-api-ssi05.azurewebsites.net`; PostgreSQL Flexible Server Burstable B1ms, PostgreSQL 16, storage 32 GB, region Japan East, database `dorm`, public access kèm "Allow Azure services" và firewall rule cho IP máy M1; Budget scope subscription Azure for Students 30 USD/tháng, reset hằng tháng, cảnh báo Actual 50% và 80% gửi về email M1; GitHub Secrets `AZURE_WEBAPP_PUBLISH_PROFILE`, `AZURE_WEBAPP_NAME` | Kiểm soát chi phí trong credit Azure for Students | 2026-12-10 | Phase 2 | M1 xác nhận 2026-12-10 |
| D-23 | Quyền Azure: M1 (Bùi Nam Khánh) là chủ subscription, toàn quyền, quản lý secret, biến môi trường, log và chi phí; M2 là Contributor trên `rg-dorm-ssi05`; M3 không có quyền Azure, theo dõi deploy qua GitHub Actions và báo M1 khi cần log | Giới hạn người giữ secret và chi phí | 2026-12-10 | Phase 2 | M1 xác nhận 2026-12-10 |
| D-21 | AI log ghi ngay ở `AI-Usage/03-prompt-log/M1.md`: mã `AI-xxx` tăng dần không đánh số lại; prompt nguyên văn (chưa có thì ghi `[CẦN BỔ SUNG]`, không viết lại); điền commit bằng commit `docs(ai-log)` riêng; mỗi mục có thẻ lĩnh vực; chỉ ghi ca "sửa/từ chối gợi ý AI" khi có bằng chứng | Đề yêu cầu log gắn commit/PR và ca sửa AI có thật | 2026-12-10 | AI-Usage | M1 chốt cho phần M1 |
| D-22 | `AGENTS.md` dùng chung cho M1/M2/M3 (commit); `CLAUDE.md` là file riêng, bị ignore, mỗi người tự tạo ở máy với dòng `@AGENTS.md`; commit/PR không ghi công AI (co-author, contributor, "Generated with"); kế hoạch riêng từng người để ở `docs/plan` (ignore). `.gitignore` chỉ bỏ qua `docs/plan/`, `docs/reference/`, `docs/DEFENSE-NOTES.md` thay cho cả `docs/`, và bỏ qua `CLAUDE.md` (thay D-12) | Không phải ai cũng dùng Claude; các công cụ AI khác đọc thẳng `AGENTS.md`; file chung trong `docs/` (ARCHITECTURE, CRUD-PATTERN, report, evidence) cần được commit | 2026-12-10 | AGENTS.md, .gitignore | **Cần M2, M3 đồng ý** |


## Cả nhóm cần biết (sau Phase 1)

- Khóa user Identity là `int`: cột trỏ tới user (ví dụ `Reading.ReaderId`) phải là `int` (D-01).
- Tên role dùng hằng số trong `Dorm.Infrastructure/Modules/Access/Roles.cs`, không gõ chuỗi tay (D-02).
- Lấy id người đang đăng nhập bằng `User.FindFirst("sub")` (D-16).
- `StaffCode` của user demo: `staff@dorm.test` = `MS001`, `staff2@dorm.test` = `MS002`, `admin@dorm.test` = `AD001` (D-18). XML mẫu của M2 dùng `MS001`.
- Migration baseline hiện chỉ gồm Identity và Housing (`M1_InitialHousingAccess`). M2, M3 thêm migration cho bảng của mình sau khi PR này merge.
- Chạy local: copy `.env.example` thành `.env`, rồi `docker compose up -d db`. Đặt user-secrets cho `Dorm.Api`: `ConnectionStrings:Default`, `Jwt:Key` (từ 32 ký tự), `Seed:Enabled`, `Seed:DemoPassword`. Áp migration bằng `dotnet ef database update -p Dorm.Infrastructure -s Dorm.Api`.
- CI chạy build, test và quét secret cho mọi PR.

## TODO

| Việc | Người làm | Khi nào |
|---|---|---|
| Gửi GitHub handle để thay `@M2-HANDLE`, `@M3-HANDLE` trong `.github/CODEOWNERS` | M2, M3 | Sớm nhất có thể |
| Xác nhận khóa `int`, tên role, claim `sub` (D-01, D-02, D-16) | M2, M3 | Trước khi viết entity |
| Shared kit: `PagedResult<T>`, `QueryParams`, ProblemDetails, Swagger JWT, CORS | M3 | D1–D3 |
| Thay các bản tạm đánh dấu `TODO(M3-shared)` và thư mục `_Temp` bằng Shared kit | M1 | Khi M3 merge |
| Cơ chế `CreatedAt/UpdatedAt` chung: giữ trong `AppDbContext` hay chuyển sang interceptor | M1, M3 | Khi làm AuditLog |
| Hồ sơ `Resident` (Approved) cho `resident@dorm.test` | M1 | Phase 3 |
| `POST /api/auth/register` (hiện trả 501) | M1 | Phase 5 |
| Các route Housing còn lại (hiện trả 501) | M1 | Phase 3, 5, 6 |

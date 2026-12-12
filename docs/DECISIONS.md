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
| D-17 | M2 làm theo từng use case, thứ tự UC08 → UC14; mỗi UC xong mới sang UC tiếp | Dễ kiểm soát, dễ review | 2026-12-08 | M2 Billing | M2 chốt |
| D-18 | Nhánh của M2 cho UC08: `nguyentien/Tariff` | M2 chọn tên | 2026-12-08 | M2 Billing | M2 chốt; quy ước kế hoạch là `feat/<module>-<mô-tả>`, cần nhóm xác nhận |
| D-19 | Mỗi `UtilityType` chỉ có 1 tariff hiện hành: unique filtered index `ux_tariff_current_per_type` (`EffectiveTo IS NULL`); tạo tariff mới tự đóng tariff cũ (`EffectiveTo = EffectiveFrom mới − 1`) trong 1 lần SaveChanges | BR-17; chặn cả 2 request tạo cùng lúc | 2026-12-08 | UC08, BR-17 | M2 chốt |
| D-20 | BR-18 (tariff đã dùng không sửa đơn giá): tạm trả "chưa dùng", đánh dấu `TODO(UC09)`; nối với `UtilityReading.TariffId` khi làm UC09 | Bảng UtilityReading chưa có | 2026-12-08 | UC08, BR-18 | M2 chốt |
| D-21 | Thêm 4 route tariff vào `SwaggerContractTests` (file của M1) | Test đang kiểm đúng danh sách route; thêm route mới làm test fail | 2026-12-08 | UC08 | M2 chốt; chờ M1 duyệt trong PR |
| D-22 | Mọi quyết định của M2 đã được M2 đồng ý đều ghi vào file này | Có một chỗ tra cứu chung cho nhóm và cho báo cáo | 2026-12-09 | M2 | M2 chốt |
| D-23 | M2 dùng file `CLAUDE.md` cục bộ (đã gitignore) ghi quy tắc làm việc, phạm vi, BR-17→35, quy ước code và quy trình ghi log/DECISIONS cho Claude Code trên terminal | Mỗi phiên Claude Code mới vẫn theo đúng quy ước nhóm và tự ghi log, quyết định | 2026-12-10 | M2 | M2 chốt |
| D-24 | Gói AI-Usage có đủ 7 phần theo kế hoạch mục 14: `01-tool-register.md`, `02-progress-timeline.md`, `03-prompt-log/`, `04-output-evaluation.md`, `05-human-verification.md`, `06-contribution-map.md`, `07-reflection.md` | Kế hoạch mục 14; thiếu gói AI thì dự án bị tính chưa hoàn thành | 2026-12-10 | AI-Usage | M2 chốt; M1, M3 điền phần của mình |
| D-25 | Prompt log đặt ở `AI-Usage/03-prompt-log/<member>.md` (M1.md, M2.md, M3.md); bỏ `AI-Usage/prompt-log.md` | Mỗi người một file riêng, đúng kế hoạch | 2026-12-10 | AI-Usage | M2 chốt |
| D-26 | Gộp log từ 07/12 đến 08/12 (trước khi có agent ghi-log) vào `03-prompt-log/M2.md`, sắp theo thời gian | Prompt log phải đầy đủ | 2026-12-10 | AI-Usage | M2 chốt |
| D-27 | Mã log dạng `AI-001`, `AI-002`…, trùng với ID trong `01-tool-register.md`; thay cho `#001` | Kế hoạch mục 14 | 2026-12-10 | AI-Usage | M2 chốt |
| D-28 | Mỗi mục log ghi commit/PR liên quan (hash), hoặc `—` nếu không đổi code, `chưa commit` nếu đang chờ | Kế hoạch: mỗi mục AI log gắn với commit hoặc PR | 2026-12-10 | AI-Usage | M2 chốt |
| D-29 | Tách phần entity Billing (UtilityReading, Invoice, InvoiceLine, Payment), migration `M2_Billing` và nháp XSD sang nhánh `feat/billing-entities` (commit a7f3d94); PR #2 chỉ còn UC08 | Giữ PR #2 nhỏ để M1 review lại nhanh | 2026-12-10 | PR #2 | M2 chốt |
| D-30 | Bỏ AuditLog khỏi PR #2 (xóa `Modules/Audit`, bỏ ghi audit trong TariffService); AuditLog do M3 làm theo BR-41. Tạo lại migration `M2_Tariff` chỉ có bảng Tariffs | Review PR #2 điểm 3: thiết kế lệch kế hoạch, là phần của M3 | 2026-12-10 | PR #2, BR-41 | M2 chốt; báo M3 |
| D-31 | Tariff mới không được có `EffectiveFrom` trước hôm nay (giờ Asia/Ho_Chi_Minh) → 400 | Tránh đóng biểu giá cũ hồi tố, làm sai hóa đơn đã lập (review PR #2 điểm 6) | 2026-12-10 | UC08, BR-17 | M2 chốt |
| D-32 | Quyền xem Tariff dùng `Roles.ReadMasterData` (Admin, MaintenanceStaff, Finance, Manager); chỉ FinanceOfficer tạo/sửa | Theo bảng phân quyền mục 4 kế hoạch (review PR #2 điểm 7) | 2026-12-10 | UC08 | M2 chốt |
| D-33 | Validate tên enum từ chuỗi bằng so tên (`UtilityTypeNames.IsValid`), không phân biệt hoa thường, không dùng `Enum.TryParse`; chỉ bắt `DbUpdateException` khi là lỗi unique (SqlState 23505) | Review PR #2 điểm 1, 2 | 2026-12-10 | UC08 | M2 chốt |
| D-34 | Test Tariff dùng `FixedTimeProvider` (ngày cố định 10/12/2026 giờ VN) truyền vào service, không tính "hôm nay" riêng trong test | Tránh lệch ngày khi test chạy qua nửa đêm | 2026-12-10 | UC08, test | M2 chốt |
| D-35 | Mọi kiểu sort của danh sách Tariff đều có `ThenBy(Id)` | Phân trang ổn định khi trùng Code/UnitPrice | 2026-12-10 | UC08 | M2 chốt |
| D-36 | Test 409: trùng Code (kiểm tra trước) và trùng tariff hiện hành cùng loại do 2 request đồng thời (interceptor chèn bản ghi ngay trước SaveChanges → lỗi 23505) | Chứng minh nhánh xử lý unique violation (D-33) | 2026-12-10 | UC08, test | M2 chốt |
| D-37 | Mã nhân viên trong XSD (`Reader/@staffCode`) theo pattern `(ST\|AD)[0-9]{3}`, khớp seed của M1 (MaintenanceStaff `ST001`, Admin `AD001`); thay cho `MS[0-9]{3}` trong kế hoạch mục 7.2 | XML do staff ghi phải qua được XSD; seed là dữ liệu thật đang dùng | 2026-12-10 | UC10, XSD, PR #3 | M2 chốt; báo M1 |
| D-38 | BR-18: `TariffService.IsUsedAsync` đọc `UtilityReadings` (`AnyAsync(r => r.TariffId == id)`), hoàn thành D-20 | Bảng UtilityReadings đã có (review PR #3 điểm 3) | 2026-12-10 | UC08, BR-18, PR #3 | M2 chốt |
| D-39 | `UtilityReadings.xsd` nhúng làm EmbeddedResource trong `Dorm.Api.csproj` (file của M1) | Kế hoạch mục 3.2; UC10 đọc XSD lúc chạy không phụ thuộc thư mục output (review PR #3 điểm 6) | 2026-12-10 | UC10, PR #3 | M2 chốt; chờ M1 duyệt trong PR |
| D-40 | Kiểm tra reading gắn đúng tariff (cùng UtilityType, Month nằm trong EffectiveFrom..EffectiveTo) làm ở service UC09, có test | Không chặn được bằng constraint 1 bảng (review PR #3 điểm 4) | 2026-12-10 | UC09, BR-18 | M2 chốt |
| D-41 | Test ràng buộc DB Billing: BR-19 trùng (Room, Month, Type), BR-20 Current < Previous, BR-34 BankTransfer thiếu ReferenceNo, BR-30 2 hóa đơn chưa hủy cùng hợp đồng/tháng, cột tính Consumption | Review PR #3 điểm 7 | 2026-12-10 | PR #3 | M2 chốt |
| D-42 | Giữ `Invoice.ResidentId` và `Invoice.RoomId` làm ảnh chụp tại lúc lập hóa đơn; `BillingService` lấy 2 giá trị này từ Contract khi lập, có test ở UC12 | Kế hoạch mục 5 có 2 cột này; giống BR-13 (hóa đơn đã lập không đổi theo dữ liệu nhà ở sau đó); báo cáo theo phòng và lọc hóa đơn của Resident không phải join qua Contract → Bed → Room (review PR #3 điểm 5) | 2026-12-10 | UC12, PR #3 | M2 chốt |
| D-43 | Áp migration lên DB Azure bằng cách app tự migrate (`Database__MigrateOnStartup=true` chỉ ở Azure) | Runner GitHub không vào được Postgres Flexible Server; App Service thì vào được; hợp với 1 instance B1 | 2026-12-09 | Phase 2 | M1 chốt |
| D-44 | `StaffCode` user demo: Staff `ST001`, Admin `AD001`, thêm Staff thứ hai `staff2@dorm.test` `ST002`; mọi user demo `IsActive = true`; seed chạy lại thì đưa `StaffCode` của user demo (chỉ các user trong `DemoUsers`) về giá trị seed nếu đang khác (kể cả trống), kể cả khi Admin đã sửa tay trên bản deploy; chấp nhận vì chỉ ảnh hưởng user demo | XSD của M2 bắt `Reader/@staffCode` theo `(ST\|AD)[0-9]{3}` (D-37) và tra Reader từ `AspNetUsers.StaffCode`; Staff thứ hai để M3 demo giao lại repair | 2026-12-10 | Phase 1 (bổ sung) | Báo M2, M3 |
| D-45 | `GET /api/contracts` nhận thêm `roomId` (tùy chọn) | Trang chi tiết phòng (drill-down Building → Room) cần hợp đồng của phòng; là tham số của endpoint có sẵn, không phải endpoint mới (giống D-07) | 2026-12-10 | Phase 6, 8 | M1 chốt |
| D-46 | Azure: resource group `rg-dorm-ssi05` (region Southeast Asia, chỉ chứa metadata); App Service `dorm-api-ssi05` Linux, .NET 10, gói Basic B1, region Japan East, URL `https://dorm-api-ssi05.azurewebsites.net`; PostgreSQL Flexible Server Burstable B1ms, PostgreSQL 16, storage 32 GB, region Japan East, database `dorm`, public access kèm "Allow Azure services" và firewall rule cho IP máy M1; Budget scope subscription Azure for Students 30 USD/tháng, reset hằng tháng, cảnh báo Actual 50% và 80% gửi về email M1; GitHub Secret `AZURE_WEBAPP_PUBLISH_PROFILE`, GitHub Variable `AZURE_WEBAPP_NAME` (`ci.yml` đọc `vars.AZURE_WEBAPP_NAME`); cần bật SCM Basic Auth Publishing Credentials trên App Service thì publish profile mới chạy (đã bật 2026-12-10); job `deploy` gọi `https://${{ vars.AZURE_WEBAPP_NAME }}.azurewebsites.net/health` sau khi deploy (`curl --retry 10 --retry-delay 15 --retry-all-errors`, vì app còn khởi động và chạy migration D-43 nên lần gọi đầu có thể bị connection refused) | Kiểm soát chi phí trong credit Azure for Students | 2026-12-10 | Phase 2 | M1 xác nhận 2026-12-10 |
| D-47 | Quyền Azure: M1 (Bùi Nam Khánh) là chủ subscription, toàn quyền, quản lý secret, biến môi trường, log và chi phí; M2 là Contributor trên `rg-dorm-ssi05`; M3 không có quyền Azure, theo dõi deploy qua GitHub Actions và báo M1 khi cần log | Giới hạn người giữ secret và chi phí | 2026-12-10 | Phase 2 | M1 xác nhận 2026-12-10 |
| D-48 | AI log ghi ngay ở `AI-Usage/03-prompt-log/M1.md` (D-25): mã `AI-xxx` tăng dần không đánh số lại; prompt nguyên văn (chưa có thì ghi `[CẦN BỔ SUNG]`, không viết lại); điền commit bằng commit `docs(ai-log)` riêng; mỗi mục có thẻ lĩnh vực; chỉ ghi ca "sửa/từ chối gợi ý AI" khi có bằng chứng | Đề yêu cầu log gắn commit/PR và ca sửa AI có thật | 2026-12-10 | AI-Usage | M1 chốt cho phần M1 |
| D-49 | `AGENTS.md` dùng chung cho M1/M2/M3 (commit); `CLAUDE.md` là file riêng, bị ignore, mỗi người tự tạo ở máy với dòng `@AGENTS.md`; commit/PR không ghi công AI (co-author, contributor, "Generated with"); kế hoạch riêng từng người để ở `docs/plan` (ignore). `.gitignore` chỉ bỏ qua `docs/plan/`, `docs/reference/`, `docs/DEFENSE-NOTES.md` thay cho cả `docs/`, và bỏ qua `CLAUDE.md` (thay D-12) | Không phải ai cũng dùng Claude; các công cụ AI khác đọc thẳng `AGENTS.md`; file chung trong `docs/` (ARCHITECTURE, CRUD-PATTERN, report, evidence) cần được commit | 2026-12-10 | AGENTS.md, .gitignore | M2, M3 đã đồng ý (PR #5, 2026-12-10) |
| D-50 | Tên nhánh `<loại>/<module>-<mô-tả>` (`housing` M1, `billing` M2, `service` M3; chữ thường, gạch ngang, không tên người), ghi trong `AGENTS.md`. Tên file AI log giữ theo D-25 (`M1.md`, `M2.md`, `M3.md`) | Thống nhất tên nhánh cả nhóm (khác D-18 của M2: `nguyentien/Tariff`) | 2026-12-10 | AGENTS.md | M1 chốt; M2, M3 đã đồng ý (PR #5, 2026-12-10) |
| D-59 | Giữ `StampTimestamps` trong `AppDbContext`; `AuditSaveChangesInterceptor` chỉ lo ghi `AuditLog` và tự mở transaction cho `pending audits` khi caller chưa mở transaction | Context tạo ngoài DI (test, design-time) vẫn có `CreatedAt/UpdatedAt`; đảm bảo dữ liệu chính + audit luôn atomic theo BR-41 (review PR #4 điểm 2, 3) | 2026-12-11 | PR #4, BR-41 | M3 cập nhật theo review M1 |
| D-60 | `RepairService.AssignAsync` ghi AuditLog với action `AssignRequest`, và cho phép reassign khi đang ở `Assigned` hoặc `InProgress` (đưa trạng thái về `Assigned`, tắt `IsCurrent` cũ) | Khớp đúng sơ đồ `ke_hoach.md` mục 6.7 (`Assigned \| InProgress --reassign(Admin)--> Assigned`); tách rõ tên action phân công với chuyển trạng thái (review PR #4 điểm 6, 7) | 2026-12-11 | PR #4, BR-37/38 | M3 cập nhật theo review M1 |
| D-61 | Mỗi user có đúng 1 role (`User.FindFirst("role")`); FE lưu JWT trong `localStorage` | Phù hợp phạm vi đồ án, đơn giản hóa phân quyền FE/BE (review PR #4 Nit a, b) | 2026-12-11 | PR #4 | M3 ghi nhận |

## Cả nhóm cần biết (sau Phase 1)

- Khóa user Identity là `int`: cột trỏ tới user (ví dụ `Reading.ReaderId`) phải là `int` (D-01).
- Tên role dùng hằng số trong `Dorm.Infrastructure/Modules/Access/Roles.cs`, không gõ chuỗi tay (D-02).
- Lấy id người đang đăng nhập bằng `User.FindFirst("sub")` (D-16).
- `StaffCode` của user demo: `staff@dorm.test` = `ST001`, `staff2@dorm.test` = `ST002`, `admin@dorm.test` = `AD001` (D-44), khớp XSD `(ST|AD)[0-9]{3}` của M2 (D-37).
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

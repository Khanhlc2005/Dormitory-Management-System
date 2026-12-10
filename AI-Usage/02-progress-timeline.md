# 02 — AI Progress Timeline (M3: Khánh Vũ)

> Mỗi mục tuân theo cấu trúc 8 trường (mục VIII trong đề): **Mã mục**, **Thời gian**, **Thành viên**, **Giai đoạn / Nhiệm vụ**, **Công cụ & Mục đích**, **Đầu ra chính**, **Đánh giá & Điều chỉnh của người làm**, **Bằng chứng kiểm chứng & Commit/PR**.

---

## Mục 1 — AI-M3-001: Kiểm tra tài liệu, môi trường & trích xuất đặc tả UI
- **Thời gian**: 10/12/2026 (Buổi chiều — Chặng 0)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Đọc kế hoạch triển khai (`ke_hoach.md`), kiểm tra môi trường máy local và trích xuất đặc tả giao diện từ 2 prototype thiết kế.
- **Công cụ & Mục đích**: Antigravity (Gemini) — kiểm tra SDK, đọc cấu trúc prototype trên Chrome DevTools và tổng hợp thành tài liệu tham chiếu cục bộ (`_local_docs/ui_spec_khanh_vu.md`).
- **Đầu ra chính**: Môi trường Docker PostgreSQL `dorm-db` chạy ổn định, `user-secrets` cấu hình local (ngoài Git), nhánh làm việc `feat/service-shared-kit`, tài liệu đặc tả UI cho M3.
- **Đánh giá & Điều chỉnh của người làm**: Phát hiện file HTML lưu bằng *Save Page As* bị mất phần script `blob:` nên đã chủ động cung cấp link artifact trực tiếp và bật Chrome remote debugging để AI đọc chính xác toàn bộ 10 màn hình.
- **Bằng chứng kiểm chứng & Commit/PR**: `dotnet test` pass 19/19 (nền M1); Swagger trả `200 OK` tại `http://localhost:5074/swagger/v1/swagger.json`.

---

## Mục 2 — AI-M3-002: Backend Shared Kit, Schema Service & Audit Interceptor
- **Thời gian**: 10/12/2026 (Chặng 1)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Xây dựng Backend Shared Kit (`PagedResult<T>`, `QueryParams`, `GlobalExceptionHandler` → RFC 7807 `ProblemDetails`, Swagger JWT, CORS), 4 entity của module Service (`MaintenanceRequest`, `Assignment`, `RequestStatusHistory`, `AuditLog`), `AuditSaveChangesInterceptor` (`BR-41`) và EF migration `M3_ServiceAndAudit`.
- **Công cụ & Mục đích**: Antigravity (Gemini) — sinh mã khung Shared Kit, EF configurations, interceptor và bộ test kiểm chứng.
- **Đầu ra chính**: `Dorm.Application/Common/*`, `Dorm.Api/Common/*`, `Dorm.Infrastructure/Modules/Service/*`, `AuditSaveChangesInterceptor.cs`, migration `20261210085533_M3_ServiceAndAudit`, `SharedKitAndAuditTests.cs`.
- **Đánh giá & Điều chỉnh của người làm**: Yêu cầu giữ nguyên constructor 1 tham số của `AppDbContext` để không ảnh hưởng `ModelTests`/`MigrationTests` của M1; thay toàn bộ `_Temp/PagedResult.cs` ở 8 file Housing; kiểm tra lọc bỏ trường nhạy cảm (`PasswordHash`, `SecurityStamp`, `Token`) và chặn sửa/xóa `AuditLog`.
- **Bằng chứng kiểm chứng & Commit/PR**: `dotnet ef database update` thành công (4 bảng mới trong `dorm-db`), `dotnet test` pass 23/23. Commit: `feat(shared): ...` / `feat(service): ...`.

---

## Mục 3 — AI-M3-003: Repairs API, AuditLog API & ServiceSeed
- **Thời gian**: 10/12/2026 (Chặng 2)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Triển khai 5 endpoint `Repairs` (`BR-36`→`BR-40`), `GET /api/audit-logs` (`BR-41`), FluentValidation và `ServiceSeed` đủ 6 trạng thái.
- **Công cụ & Mục đích**: Antigravity (Gemini) — viết `RepairService`, `AuditLogService`, controllers, validators, `ServiceSeed` và integration tests.
- **Đầu ra chính**: `RepairsController`, `RepairService`, `RepairValidators`, `AuditLogsController`, `AuditLogService`, `ServiceSeed`, `RepairAndAuditApiTests`.
- **Đánh giá & Điều chỉnh của người làm**: Sửa lỗi `SwaggerContractTests` của M1 (`BeEquivalentTo` → `Contain`) để 25 route của M1 và các route mới của M2/M3 cùng pass; xử lý tắt `IsCurrent = false` trước khi chèn `Assignment` mới trong cùng transaction để không vi phạm filtered unique index trên PostgreSQL.
- **Bằng chứng kiểm chứng & Commit/PR**: `dotnet test` pass 27/27 (kiểm tra đầy đủ `401/403/400/404/409` và ghi nhận `AuditLog`). Commit: `feat(service): ...`.

---

## Mục 4 — AI-M3-004: Dashboard API & Unit/Integration Tests
- **Thời gian**: 10/12/2026 (Chặng 3)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Xây dựng 4 endpoint aggregate `/api/dashboard/summary`, `/by-building`, `/monthly`, `/abnormal-usage` theo mục 8 của `ke_hoach.md` và viết bộ Unit/Integration Test.
- **Công cụ & Mục đích**: Antigravity (Gemini) — triển khai `ReportService`, `ReportCalculations`, `DashboardController`, `ServiceUnitTests` và `DashboardApiTests`.
- **Đánh giá & Điều chỉnh của người làm**: Kiểm tra công thức chia cho 0 (`usableBeds == 0` trả `null` để FE hiển thị `N/A`); sửa lỗi kiểu dữ liệu literal `[InlineData]` (`100` → `100.0` cho tham số `double?`); bổ sung cấu hình `AbnormalUsage:High/Low` vào `appsettings.json` khi rà soát lại `ke_hoach.md`.
- **Bằng chứng kiểm chứng & Commit/PR**: `dotnet test` pass 66/66 (24 ca ma trận `BR-37`, công thức `OccupancyRate`, `OpenRepairs`, `ClassifyAbnormalUsage`, phân quyền `401/403/200`). Commit: `feat(service): ...`.

---

## Mục 5 — AI-M3-005: Khung Frontend dùng chung (`dorm-web/`)
- **Thời gian**: 10/12/2026 (Chặng 4)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Khởi tạo React + Vite + TypeScript + Ant Design + TanStack Query + Axios + HashRouter; dựng `AuthContext`, `RoleGuard`, `MainLayout` (Sidebar 5 role + badge Open Repairs), `PageHeader` và bộ Shared Components (`StatusTag`, `MoneyText`, `ListPage`, `ConfirmModal`, `LoadingState`/`EmptyState`/`ErrorState`).
- **Công cụ & Mục đích**: Antigravity (Gemini) — scaffold project, viết khung FE và kiểm chứng chạy thực tế qua Chrome.
- **Đánh giá & Điều chỉnh của người làm**: Từ chối giao diện `LoginPage` dạng 1 card đơn giản ở lần tạo đầu vì không khớp bản thiết kế mẫu; yêu cầu AI thiết kế lại thành bố cục 2 cột split-screen (Hero panel trái + Tabs & 5 thẻ Demo accounts phải) và không hardcode mật khẩu demo vào mã nguồn.
- **Bằng chứng kiểm chứng & Commit/PR**: `npm run build` 0 lỗi TypeScript; kiểm chứng live 7/7 bước đăng nhập/đổi role/chặn `403` trên Chrome. Commit: `feat(web): ...`.

---

## Mục 6 — AI-M3-006: 3 Màn hình Frontend M3 & Kiểm chứng E2E
- **Thời gian**: 10/12/2026 (Chặng 5)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Xây dựng `RepairsPage` (3 góc nhìn theo role + Drawer chi tiết + Timeline), `DashboardPage` (5 KPI, 3 biểu đồ Recharts, 3 bảng, drill-down, Export CSV UTF-8 BOM), `AuditLogPage` (4 filter + bảng 5 cột + Modal Diff JSON).
- **Công cụ & Mục đích**: Antigravity (Gemini) — viết code 3 màn hình, 2 endpoint lookup phụ trợ (`assignable-staff`, `available-rooms`), chạy audit toàn diện và kiểm chứng E2E trên Chrome.
- **Đánh giá & Điều chỉnh của người làm**: Yêu cầu audit toàn bộ 4 hạng mục so với tài liệu gốc; phát hiện và sửa cảnh báo AntD v6 (`destroyOnClose` → `destroyOnHidden`) và thêm cấu hình `AbnormalUsage` trong `appsettings.json`.
- **Bằng chứng kiểm chứng & Commit/PR**: `npm run build` pass (`1.60s`), `dotnet test` pass 66/66, E2E 5/5 bước trên Chrome pass với 42/42 request HTTP `200`/`201`, 0 lỗi JS/Recharts. Commit: `feat(web): ...`.

---

## Mục 7 — AI-M3-007: Postman Collection, Báo cáo M3 & Gói AI-Usage
- **Thời gian**: 10/12/2026 (Chặng 6)
- **Thành viên**: Khánh Vũ (M3)
- **Giai đoạn / Nhiệm vụ**: Tạo bộ Postman Collection JSON cho toàn bộ endpoint M3 (ca thành công + ca lỗi + test script), bản thảo 3 chương báo cáo & sơ đồ Use Case, hoàn thiện gói `AI-Usage` phần M3 và đẩy nhánh `feat/service-shared-kit`.
- **Công cụ & Mục đích**: Antigravity (Gemini) — tổng hợp tài liệu dựa trên mã nguồn thực tế và kết quả kiểm thử đã chạy.
- **Đánh giá & Điều chỉnh của người làm**: Kiểm tra chéo toàn bộ file JSON/Markdown đảm bảo dùng biến `{{demoPassword}}` / placeholder, không lộ secret (gitleaks clean), kiểm tra `git status` không dính `.env` hoặc `_local_docs/`.
- **Bằng chứng kiểm chứng & Commit/PR**: `dotnet test` 66/66 pass, `npm run build` pass, push thành công lên nhánh `feat/service-shared-kit`.

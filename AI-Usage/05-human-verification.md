# 05 — Human Verification Evidence (M3: Khánh Vũ)

> Tài liệu ghi nhận các kiểm chứng thực tế do **Khánh Vũ (M3)** trực tiếp thực hiện và xác nhận trước khi mở Pull Request vào `main`. *(Phần kiểm tay 1 hóa đơn A101 thuộc phạm vi M2 — Tiến sẽ bổ sung vào file này ở D10.)*

---

## 1. Kiểm chứng Cơ sở dữ liệu & Migration (PostgreSQL 16 Docker)
- **Lệnh thực thi**: `dotnet ef database update -p Dorm.Infrastructure -s Dorm.Api`
- **Kết quả**: Áp dụng thành công migration `20261210085533_M3_ServiceAndAudit`.
- **Truy vấn xác nhận bảng trên `dorm-db`**:
  - Xác nhận đủ 4 bảng mới: `Assignments`, `AuditLogs`, `MaintenanceRequests`, `RequestStatusHistories`.
  - Xác nhận `AuditLogs.OldValues` & `AuditLogs.NewValues` kiểu `jsonb`; `Assignments` có filtered unique index `ix_assignments_request_current` với điều kiện `"IsCurrent" = true`; `MaintenanceRequests.RequestNo` unique.

---

## 2. Kiểm chứng Bộ test tự động (`dotnet test Dorm.sln`)
- **Kết quả chạy thực tế**: **Passed 66 / 66** (`Failed: 0`, `Skipped: 0`), bao gồm:
  - **19 test gốc của M1** (`AuthLoginTests`, `MigrationTests`, `ModelTests`, `SwaggerContractTests`) — xác nhận không làm gãy module Housing/Access.
  - **4 test Chặng 1** (`SharedKitAndAuditTests`): schema/constraints Service, clamping `QueryParams`, `GlobalExceptionHandler` (`400/404/409/500`), và `AuditSaveChangesInterceptor` (Create/Update, ẩn `PasswordHash`, chặn sửa `AuditLog` theo `BR-41`).
  - **4 test Chặng 2** (`RepairAndAuditApiTests`): `ServiceSeed` idempotent đủ 6 trạng thái, phân quyền `401/403` cho Repairs & AuditLogs, `BR-36` validation & phạm vi hợp đồng Active, toàn bộ luồng `BR-37`/`BR-38`/`BR-39` và kiểm chứng bản ghi `ChangeRequestStatus` trong `AuditLogs`.
  - **39 test Chặng 3** (`ServiceUnitTests` + `DashboardApiTests`): 24 ca ma trận chuyển trạng thái `BR-37`, công thức `OccupancyRate` (kể cả chia cho `0` trả `null`), `OpenRepairs`, `ClassifyAbnormalUsage`, phân quyền `401/403/200` trên 4 endpoint Dashboard và xử lý tòa nhà trống / thiếu dữ liệu Billing.

---

## 3. Kiểm chứng Frontend Build & E2E thực tế (FE `dorm-web` ↔ BE `Dorm.Api` ↔ PostgreSQL)
- **Build TypeScript + Vite**: `npm run build` trong `dorm-web/` → **0 lỗi TypeScript**, bundle thành công (`1.60s`).
- **Kiểm chứng E2E trên Google Chrome (chạy thật nối API local)**:
  1. **Đăng nhập & Phân quyền Sidebar / RoleGuard**:
     - Đăng nhập `admin@dorm.test` → vào `#/dashboard`, Sidebar hiện đủ 4 nhóm (`OVERVIEW`, `HOUSING`, `OPERATIONS`, `RECORDS`) và badge **`3 open`** tại *Repair requests*.
     - Đăng nhập `resident@dorm.test` → vào `#/my-dorm`, Sidebar chỉ hiện `MY ACCOUNT`; truy cập trực tiếp `#/audit-logs` bị `RoleGuard` chuyển về **`#/403` (403 Forbidden)**.
  2. **Luồng Repair Requests đầy đủ (`Submitted → Assigned → InProgress → Completed`)**:
     - Resident mở *Report a problem* (phòng `A101` tự động chọn sẵn, bộ đếm ký tự `0/100` & `0/1,000` hoạt động) → tạo đơn `REQ-20261210-5632` (`POST /api/repairs` → `201`).
     - Admin mở Kanban 3 cột, click đơn → mở `RepairDetailDrawer`, chọn `Demo Staff`, bấm `Assign` (`POST /api/repairs/{id}/assign` → `200`) → chuyển sang `Assigned`.
     - Maintenance Staff mở `My repair jobs`, bấm `Start work` (`PATCH /api/repairs/{id}/status` → `200`) → `InProgress`; sau đó bấm `Complete` + nhập `ResolutionNote` (`200`) → `Completed`, timeline `Status history` hiển thị đủ 4 mốc.
  3. **Audit Log & Diff JSON**:
     - Admin mở `#/audit-logs`, lọc `Entity = MaintenanceRequest` → hiện đủ các bản ghi `Create` và `ChangeRequestStatus`; bấm `Diff` hiển thị đúng JSON `OldValues` vs `NewValues`.
  4. **Dashboard & Export CSV**:
     - Admin mở `#/dashboard` → hiển thị đủ 5 KPI, 3 biểu đồ Recharts (Bar, Line, Donut), bảng `Summary by building` + dòng `Total`, trạng thái trống gọn gàng cho `Abnormal usage` và `Overdue invoices`, bấm `Export CSV` tải file thành công không lỗi.
  - **Tổng kết mạng & console**: **42/42** HTTP request trả `200`/`201`, **0 lỗi JS runtime / Recharts**.

---

## 4. Kiểm chứng Bảo mật & Git Hygiene (`D-15`)
- Xác nhận `.env` và `_local_docs/` được `.gitignore` loại trừ, hoàn toàn không nằm trong staged/tracked files.
- Xác nhận không có mật khẩu demo, JWT key hay connection string thật trong mã nguồn, file Markdown hay Postman Collection.

# Bằng chứng Phase 08 (phần M1)

Chạy ngày 2026-12-15 trên nhánh `fix/housing-hardening`, máy local, PostgreSQL 16 tạm, dữ liệu seed giả. **Chưa phải E2E trên bản deploy.**

- [e2e-local.md](e2e-local.md): 8 bước qua API, kèm truy vấn SQL và KPI trước/sau.
- [permission-matrix-m2-m3.md](permission-matrix-m2-m3.md): phân quyền thực tế của endpoint M2, M3.
- Ảnh: [chi tiết phòng](02-drilldown-room.png), [hợp đồng theo giường, chụp trước D-98](05-contracts-bed.png), [Dashboard sau thanh toán](07-dashboard-after-payment.png), [Staff xem phòng](08-room-as-staff.png).
- XML export tháng 11/2026 đạt `UtilityReadings.xsd` (14 bản ghi). Ba file sai trong `docs/xml-samples/` bị chặn, không lưu dòng nào.
- Bản deploy (chỉ đọc): `/health` 200; CORS cho `https://khanhlc2005.github.io` đúng; 26 endpoint GET không token đều 401.

## Kết quả 8 bước (local)

Cả 8 bước chạy được. Revenue 38.668.666 → 40.198.666 và Outstanding 30.002.334 → 28.472.334 sau khi thu 1.530.000.

## Lỗi còn lại, theo chủ module

| # | Chủ | Vấn đề | Bằng chứng |
|---|---|---|---|
| 1 | M2 | Dashboard mở `/invoices?overdue=true` nhưng màn Invoices không đọc query, nên hiện danh sách chưa lọc | `InvoicesPage.tsx` dùng `useState(false)` |
| 2 | M2 | Chi tiết phòng chưa có chỉ số và hóa đơn của phòng | `TODO(M2)` trong `BuildingsPage.tsx` |
| 3 | M3 | Thẻ "Overdue invoices" luôn ghi không có hóa đơn quá hạn, dù KPI báo 14 | Ảnh Dashboard; `DashboardPage.tsx` |
| 4 | M3 | Dashboard chỉ drill-down tới tòa nhà; bảng "Abnormal usage" không mở được phòng | `DashboardPage.tsx` |
| 5 | M3 | 401/403 trả body rỗng, không phải ProblemDetails | `e2e-local.md`, mục kiểm thêm |
| 6 | M3 | Cần xác nhận: MaintenanceStaff xem được doanh thu trên Dashboard | `permission-matrix-m2-m3.md` |
| 7 | M3 | Message và nhãn còn tiếng Việt (Repair, Dashboard) | PR #22 đang mở |
| 8 | M1 | NuGet cảnh báo lỗ hổng: Identity 10.0.15, `Microsoft.Bcl.Cryptography` 10.0.2 | Output `dotnet test` |

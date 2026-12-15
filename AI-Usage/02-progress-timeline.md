# 02 – Progress timeline

Mỗi ngày một mục cho từng thành viên: đã làm gì, AI hỗ trợ ở đâu (mã AI-xxx), kết quả, vướng mắc.

## M2 – Tiến

| Ngày | Đã làm | AI liên quan | Kết quả / vướng mắc |
|---|---|---|---|
| 07/12 | Đọc đề SSI-05, review sequence diagram | AI-001, AI-002 | Danh sách 6 điểm cần sửa diagram |
| 08/12 | SRS UC08–UC14; đọc project mẫu của giảng viên; pull code nhóm; code UC08 Tariff; build, migration M2_Tariff, test | AI-003 → AI-039 | Build OK, 19/19 test pass. Review phát hiện 2 lỗi validator |
| 09/12 | Đọc kế hoạch triển khai; đối chiếu UC08 với kế hoạch; quy tắc ghi DECISIONS (D-17 → D-22); commit UC08 | AI-040 → AI-048 | Commit a35ff2a. Còn: AuditLog (phần M3), thiếu Unit, 2 lỗi validator, entity D1 |
| 10/12 | CLAUDE.md cục bộ (D-23); đủ 7 file AI-Usage, gộp prompt log (D-24 → D-28); entity Billing + migration M2_Billing + nháp XSD; sửa PR #2 theo review của M1 và tự review (D-29 → D-36); PR #2 merge (9a8a905); mở PR #3 (6455ff0) | AI-049 → AI-058 | PR #2 đã merge. PR #3 chờ review. Còn: Unit cho Tariff, BR-18, 4 lựa chọn thiết kế chờ duyệt |
| 10/12 (tối) | Sửa PR #3 theo review (D-37, XSD staffCode); review PR #5 (M1); UC09 Readings API nhập tay (BR-18 → BR-24) | AI-059 → AI-064 | PR #3 merge; 57/57 test pass |
| 11/12 | Review PR #7 (M1); đổi cấu trúc log M2 theo M1.md | AI-065, AI-066 | Comment review đã gửi |
| 12/12 | Sửa PR #6 theo review và re-review (D-60, D-61), gỡ conflict sau PR #7; UC10 Import XML (D-65 → D-68), sửa theo review PR #8 (D-69, D-70); review PR #9 (M1) | AI-067 → AI-072 | PR #6, #8 merge; 203/203 test pass. Lỗi: mất `xs:unique` (test bắt được) |
| 13/12 | UC12 sinh hóa đơn (D-73, D-74, D-78), UC13 hủy, UC14 thanh toán (D-75 → D-77), sửa nhiều vòng review PR #11, #13; review PR #12, #16, #19; UC11 Export XML + file mẫu (D-81); issue #18 tiếng Anh (D-88); BillingSeed (D-89); giao diện Billing | AI-073 → AI-088 | PR #11, #13, #15 merge. Kiểm tay A101 đạt qua test. Hết ngày đóng băng tính năng theo kế hoạch nhóm (13/12) |
| 14/12 | Sửa review PR #21 (seed), #20, #24; gỡ conflict #20, #21, #24; review PR #16, #23 | AI-089 → AI-096 | PR #20, #21, #24 merge |
| 15/12 | Gói AI-Usage phần M2 (02, 04, 05, 06) và sửa theo review PR #25; re-review PR #23 lần 3 | AI-097 → AI-099 | PR #23 merge (07:22) |

## M1 – Khánh Bùi

| Ngày | Đã làm | AI liên quan | Kết quả / vướng mắc |
|---|---|---|---|
| 07/12 | Kế hoạch M1; tạo solution, nối repo (xử lý SHA-256); Phase 01: Identity + JWT, entity, migration, CI | AI-001 → AI-004 | PR #1. Lỗi claim JWT làm mọi kiểm role trả 403, đã sửa (D-16) |
| 09/12 | Phase 02: `/health`, job deploy Azure | AI-005 | Build/test local xanh; lần deploy đầu chưa chạy |
| 10/12 | Đồng bộ plan v2, v3; gộp `main`, sửa theo review PR #5 | AI-006 → AI-010 | PR #5; 41/41 test |
| 11/12 | Phase 03: Buildings/Rooms/Beds API, HousingSeed v1; sửa health check | AI-011, AI-012 | 102/102 test |
| 12/12 | Sửa theo review PR #7; Phase 04A: đăng ký, deploy GitHub Pages; review PR #9 | AI-013 → AI-016 | PR #7, #9 |
| 13/12 | Phase 04B: màn Buildings–Rooms–Beds; Phase 05: Residents; giao diện tiếng Anh (issue #18) | AI-017 → AI-022 | PR #12, #16, #19; 299/299 test |
| 14/12 | Phase 06: Contracts API chống trùng; sửa `RepairService` theo D-90 | AI-023, AI-024 | PR #23; 329/329 test |
| 15/12 | Phase 07 → 10: tab Contracts và seed demo; rà phân quyền, E2E local; test theo BR, Postman; tài liệu | AI-100, AI-102, AI-106 → AI-108 | PR #26, #28, #31; 492/492 test; Newman 119/119 trên Azure. Chưa chạy E2E đầy đủ trên bản deploy |

## M3 – Khánh Vũ

| Ngày | Đã làm | AI liên quan | Kết quả / vướng mắc |
|---|---|---|---|
| 10/12 | Kiểm tra môi trường (`.NET 10`, `Node 22`, Docker Postgres), trích xuất đặc tả UI (`ui_spec_khanh_vu.md`), dựng Backend Shared Kit, 4 entity Service + `AuditSaveChangesInterceptor`, migration `M3_ServiceAndAudit` | AI-M3-001, AI-M3-002 | `dotnet ef database update` thành công, `dotnet test` 23/23 pass |
| 10/12 | Hoàn thiện Repairs API (`BR-36`→`BR-40`), AuditLogs API, `ServiceSeed`, Dashboard API (4 endpoint) và bộ 47 test mới | AI-M3-003, AI-M3-004 | Sửa `SwaggerContractTests` (`Contain`), `dotnet test` 66/66 pass |
| 10/12 | Dựng khung FE `dorm-web/` + 3 màn hình (`Repair Requests`, `Dashboard`, `Audit Log`), test E2E Chrome, viết Postman Collection (38 requests) & gói `AI-Usage` M3 | AI-M3-005, AI-M3-006, AI-M3-007 | Sửa `LoginPage` split-screen, `npm run build` 0 lỗi, E2E 42/42 request `200`/`201` |

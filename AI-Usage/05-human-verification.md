# 05 – Human verification

Người đã kiểm chứng đầu ra AI như thế nào (build, test, đối chiếu tài liệu, kiểm tay).

## M2 – Tiến

| ID | Cách kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|---|
| AI-030 | `dotnet build Dorm.sln` | 4 project build thành công | Log terminal 08/12 22:10 |
| AI-035 | Mở file migration `20261208151739_M2_Tariff.cs` | Có bảng Tariffs, check constraint, unique index; có thêm AuditLogs (phần M3) | File migration |
| AI-036 | `dotnet test Dorm.sln` (Testcontainers PostgreSQL) | 19/19 pass, migration áp lên PostgreSQL thật | Log terminal 08/12 22:21 |
| AI-040 | Đối chiếu code UC08 với kế hoạch triển khai | 4 chỗ lệch kế hoạch | — |
| AI-064 | `dotnet test` (UC09) | 57/57 pass, 0 skipped | Log terminal 10/12 |
| AI-069 | `dotnet test` sau review PR #6 | 136/136 pass | Log terminal 12/12 |
| AI-070 | `dotnet test` UC10 | Lần 1: 195/196 (fail test trùng khóa → phát hiện mất `xs:unique`); sửa → 196/196 | Log terminal 12/12 |
| AI-071 | `dotnet test` sau review PR #8 | Lần 1: 202/203 (test thiếu file); sửa → 203/203 | Log terminal 12/12 |
| AI-073 | `dotnet test` UC12, test `Manual_check_room_A101_november_2026` | Xanh; A101 khớp kiểm tay | CI PR #11 |
| AI-081 | `dotnet test` UC11; lxml validate 4 file mẫu | Lần 1 lỗi build CS1503; sửa → pass; mẫu khớp mong đợi | Log terminal 13/12, CI PR #15 |
| AI-087 | `BillingSeedTests`: seed → import `valid.xml` → sinh tháng 11 | A101: X 1.680.000, Y 840.000 | CI PR #21 |
| AI-088 | `tsc -b`, `vite build`, `oxlint` | Không lỗi | CI PR #24 (job frontend) |
| AI-088, AI-096 | Kiểm tay luồng giao diện Billing (import/export XML, sinh hóa đơn, thanh toán, hủy, `/my-dorm`) | Bản AI-088: build/lint đạt, chưa chạy được trên trình duyệt (backend local thiếu user-secrets). Bản sửa AI-096 (PR #24): **chưa kiểm tay lại**. Dự kiến chạy lại ngày 15/12 sau khi cấu hình user-secrets, kết quả ghi bổ sung vào bảng này | `tsc`, `vite build`, `oxlint`; CI PR #24 |
| AI-062, 065, 072, 076, 080, 084, 085, 090, 094, 095 | Review chéo PR của M1 bằng `git diff` | Phát hiện trùng số D-xx (PR #9, #12, #16), lệch XSD/D-52, thiếu `BTREE_GIST` trong `azure.extensions` trên Azure (comment review PR #23, AI-094, AI-095) | Comment trên PR #5, #7, #9, #12, #16, #19, #23 |
| AI-111 | Kiểm thử giao diện Billing 15/12 (bảng bên dưới); sửa `IsCurrent`, validate ô thanh toán và ô giá; `tsc -b`, `oxlint` | Đạt phần lớn; T2, T3, I7 sửa ở AI-111; C1, D1 chưa đạt | Ảnh `Ket-qua-test-SSI05`; `dotnet test` pass |

### Kiểm thử giao diện Billing (15/12, Tiến)

Ảnh lưu ngoài repo (thư mục `Ket-qua-test-SSI05`, 42 ảnh, tên ảnh theo mã ca). Tài khoản Finance Officer, Dormitory Admin, Resident.

| Ca | Kết quả | Ghi chú |
|---|---|---|
| R1–R5, R7–R11 | Đạt | Import `invalid-1.xml`, `invalid-2.xml`, `invalid-business.xml`, file rỗng, file `.txt` đều hiện bảng lỗi, không trắng trang (sửa ở AI-103) |
| R6 | Đạt có điều kiện | Trong buổi test: `valid.xml` gốc 6 dòng bị chặn BR-21 (dòng A101-Electricity tháng 11, vì ca R2 đã tạo chỉ số A101-Electricity tháng 2026-12). Bỏ dòng đó rồi import lại thì thành công 5 dòng. Lần từ chối đầu tiên sáng 15/12 trên Pages (AI-103) xảy ra trước buổi test: nguyên nhân chưa xác định vì lúc đó trang trắng nên không thấy bảng lỗi. Cần import lại `valid.xml` sau khi reset DB để chốt |
| T1, T4 | Đạt | Resident không vào được tab Tariffs |
| T2 | Lỗi → sửa ở AI-111 | ELEC-2026 còn hiệu lực đến 2029-12-31 nhưng hiện Expired; ELEC-TEST-2030 chưa hiệu lực nhưng hiện Current (`IsCurrent` tính theo `EffectiveTo == null`). Giá cũ sau khi sửa bằng `PUT /api/tariffs/3`: nghi trình duyệt cache GET (không có `Cache-Control`), chờ kiểm chứng DevTools |
| T3 | Lỗi → sửa ở AI-111 | Nhập giá 0, ô nhập tự đổi thành 1 và tạo được tariff; người dùng không được báo |
| I1–I6, I8–I11 | Đạt | Hủy bị chặn khi đã có thanh toán; tiền mặt không gửi mã tham chiếu |
| I7 | Đạt (chặn bằng UI) → sửa ở AI-111 | Số tiền vượt số còn nợ bị ô nhập tự cắt rồi lưu thành trả đủ, không báo. Drawer chưa cập nhật trong ảnh chụp 1,2 giây sau khi lưu; I6, I8 cùng độ trễ thì đã cập nhật nên nhiều khả năng do chụp sớm, chưa mở lại để kiểm chứng |
| M1–M3 | Đạt | Resident chỉ thấy dữ liệu của mình; `/readings`, `/invoices` → 403 |
| C1 | Chưa đạt | Tab B vẫn ở Invoices sau khi tab A đăng xuất; test trước khi PR #35 (issue #30) merge, cần test lại |
| C2 | Đạt | F5 không mất phiên |
| D1 | Chưa đạt | `/invoices?overdue=true` chưa lọc (`InvoicesPage` chưa đọc tham số URL, việc M2 còn tồn) |
| D2 | Đạt | Tháng 2026-11: A201 Electricity = 0, Water = 0, cờ "Zero · occupied" |

Buổi test đã đổi dữ liệu demo (tariff ELEC-TEST-2030, chỉ số 2026-12, 5 chỉ số tháng 11, 3 hóa đơn, hủy và thanh toán hóa đơn). Trước buổi bảo vệ 17/12 phải reset DB và chạy lại seed; chỉ xóa chỉ số tháng 12 thì `valid.xml` vẫn bị BR-19 (mỗi phòng, tháng, loại chỉ một chỉ số) chặn ở 5 dòng tháng 11 đã import trong buổi test.

### Kiểm tay 1 hóa đơn (bắt buộc theo đề)

Phòng A101, tháng 11/2026 (30 ngày), giá giường 1.200.000 đ. Cư dân X ở cả tháng (30 ngày), Y vào ngày 16/11 (15 ngày). Tổng resident-days = 45.

| Khoản | Cách tính | X | Y |
|---|---|---|---|
| Tiền phòng (BR-26) | 1.200.000 × ngày ở / 30 | 1.200.000 | 600.000 |
| Điện (BR-27) | 1.250 → 1.400 = 150 kWh × 3.000 = 450.000; chia 30/45 và 15/45 | 300.000 | 150.000 |
| Nước (BR-27) | 300 → 318 = 18 m³ × 15.000 = 270.000; chia 30/45 và 15/45 | 180.000 | 90.000 |
| **Tổng** | | **1.680.000** | **840.000** |

Không có phần lẻ nên BR-28 không phát sinh. Đối chiếu với hệ thống:
- Test `InvoiceGenerationTests.Manual_check_room_A101_november_2026` (dữ liệu dựng tay) – đạt.
- Test `BillingSeedTests.Seed_then_import_valid_xml_and_generate_november_matches_manual_check`: seed → import `docs/xml-samples/valid.xml` → `POST /api/invoices/generate` tháng 2026-11 → hóa đơn A101 của `resident@dorm.test` = 1.680.000, `billing.y@dorm.test` = 840.000 – đạt.
- Phần lẻ BR-28 kiểm riêng ở `BR28_remainder_goes_to_smallest_contract_id` (3.000 đ chia 30/46 và 16/46 → 1.957 + 1.043).

## M1 – Khánh Bùi

| ID | Cách kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|---|
| AI-003 | `git rev-parse --show-object-format`, `git ls-remote`, `dotnet build` | `sha1`, mã 40 ký tự, build xanh | `72f2e52` |
| AI-004 | `dotnet test` với Testcontainers | 19/19 pass | CI PR #1 |
| AI-008 | `git merge-base --is-ancestor`, `git log --graph` | Một đường thẳng, không có merge commit | PR #5 |
| AI-011, AI-014 | `dotnet test` | 102/102, sau sửa review 107/107 | PR #7 |
| AI-015, AI-017 | Chạy bản build trong Edge headless | Màn đăng ký và Buildings–Rooms–Beds chạy được | PR #9, #12 |
| AI-019, AI-022 | `dotnet test`, `npm run build`, `npm run lint` | 279/279, sau sửa review 299/299 | PR #16 |
| AI-023 | `dotnet test` ba lượt; tạm gỡ khóa và constraint | 329/329; test đồng thời đỏ khi gỡ cả hai | PR #23 |
| AI-100 | `dotnet test`, `npm test`, Edge headless với Postgres tạm | 335/335; wizard, lỗi 409 BR-11, terminate chạy đúng | PR #26 |
| AI-102 | E2E 8 bước qua API, ma trận phân quyền, clone sạch theo README | 489/489; 8 bước chạy được ở local | `docs/evidence/e2e-m1/`, PR #28 |
| AI-106 | `dotnet test` ba lượt; Newman trên bản deploy | 492/492; 84 request, 119/119 assertion | `docs/evidence/br-test-matrix-m1.md`, `postman-m1.json`, PR #31 |

## M3 – Khánh Vũ

| ID | Cách kiểm chứng | Kết quả | Bằng chứng |
|---|---|---|---|
| AI-M3-002 | `dotnet ef database update` & kiểm tra bảng trên PostgreSQL | Áp dụng thành công migration `M3_ServiceAndAudit`, đủ 4 bảng & filtered unique index | Terminal log & `SharedKitAndAuditTests` |
| AI-M3-004 | `dotnet test Dorm.sln` (Unit + WebApplicationFactory + Testcontainers) | **66/66 pass** (19 test M1 + 47 test mới M3) | Log terminal (`0` fail, `0` skip) |
| AI-M3-005 | Chạy `dorm-web` (`npm run build` + kiểm chứng live Chrome) | Build 0 lỗi TS; đăng nhập Admin/Resident, Sidebar 5 role, `RoleGuard` → `403` | `recording.mp4` |
| AI-M3-006 | Kiểm chứng E2E trên Chrome (`Resident tạo → Admin Assign → Staff Start/Complete → Audit Log Diff → Dashboard CSV`) | 5/5 bước đạt, 42/42 HTTP `200`/`201`, 0 lỗi JS | `recording_2.mp4` & `postman/Dorm_Service_M3.postman_collection.json` |

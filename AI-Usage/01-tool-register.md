# 01 – Tool register

Mỗi lần dùng AI một dòng. ID trùng với `03-prompt-log/<member>.md`.

| ID | Member | Tool | Phase | Mục đích | Decision | Verification | Commit |
|---|---|---|---|---|---|---|---|
| AI-001 | M1 | Claude (chat) | Planning | Dựng kế hoạch triển khai M1 theo phase | Sửa: bổ sung CI/CD, nối repo, review trước khi push | Đối chiếu file kế hoạch nhóm | — (file riêng) |
| AI-002 | M1 | Claude (chat) | Planning | Tạo solution trên Visual Studio và nối với repo | Dùng | Build xanh ở Phase 00 | — (không đổi code) |
| AI-003 | M1 | Claude (chat), Claude Code | Code / Deployment | Phase 00: sự cố repo SHA-256, nối repo | Sửa / từ chối gợi ý đầu | `git rev-parse --show-object-format`, `git ls-remote`, `dotnet build` | `72f2e52` |
| AI-004 | M1 | Claude Code | Code / Tests | Phase 01: Identity + JWT, entity M1, migration, CI | Sửa: claim JWT đổi sang tên ngắn (D-16) | `dotnet test` 19/19; CI | `28cad45`, `a63fed2`, `b3af995`, `f6eab3b`, `dd0e826`, `8a03b1f` (PR #1) |
| AI-005 | M1 | Claude Code | Deployment | Phase 02: `/health`, job deploy Azure | Dùng | Build/test local | `37974ff` (PR #5) |
| AI-006 | M1 | Claude (chat) | Planning | Rà AI-Usage, soạn plan v2 | Dùng | Đối chiếu file kế hoạch nhóm | — (file riêng) |
| AI-007 | M1 | Claude Code | Code / Tests | Đồng bộ plan v2, StaffCode seed | Dùng code; từ chối đề xuất thứ tự push (AI-008) | `dotnet test`, quét secret | `510808d`, `5888437`, `94924cf`, `e2d0c2f`, `e665f95` (PR #5) |
| AI-008 | M1 | Claude (chat), Claude Code | Code / Deployment | Đồng bộ plan v3: một PR, AGENTS.md chung | Từ chối một phần | `git merge-base`, `git log --graph` | `72bd1d1`, `94c15aa`, `f786181`, `e0435f9`, `c444990`, `65cd91a` (PR #5) |
| AI-009 | M1 | Claude (chat), Claude Code | Code / Tests | Gộp `main`, sửa theo review PR #5 | Dùng | `dotnet test` 41/41 | `596e011`, `01fb50e`, `158a1da`, `aa0806f`, `7da2cab`, `06fc2c3`, `8c7a1e0` (PR #5) |
| AI-010 | M1 | Claude Code | Deployment | Sửa health check sau deploy | Dùng | `git diff` | `8d12a19` (PR #5) |
| AI-011 | M1 | Claude Code | Code / Tests | Phase 03: Buildings/Rooms/Beds API, HousingSeed v1 | Sửa theo review PR #7 (AI-013, AI-014) | `dotnet test` 102/102 | `09b1cde`, `f01d720`, `e0c02d2`, `dc1d6b7` (PR #7) |
| AI-012 | M1 | Claude Code | Deployment | Sửa hostname health check của job deploy | Dùng | `actionlint`, `git diff` | `2e1e67f` (PR #7) |
| AI-013 | M1 | Claude Code | Code | Sửa vị trí D-51 → D-58 theo review PR #7 | Sửa theo review của M2 | `grep`, `git diff --numstat` | `80424b9` (PR #7) |
| AI-014 | M1 | Claude Code | Code / Tests | Sửa 5 góp ý review PR #7 | Dùng | `dotnet test` 107/107 | `fa495cb`, `8f31bba`, `77362a2`, `efb17df`, `6628bcd` (PR #7) |
| AI-023 | M1 | Claude Code | Code / Tests | Phase 06: Contracts API chống trùng (BR-11 → BR-16) | Sửa spec: Terminated giữ chỗ đến `EndDate` (D-90) | `dotnet test` 329/329; thử gỡ khóa và constraint | `2ff44d4` (PR #23) |
| AI-015 | M1 | Claude Code | Code / Deployment | Phase 04A: form đăng ký, sinh type API, deploy FE lên GitHub Pages | Dùng nguyên | `npm run build`, `npm run lint`, chạy bản build trong Edge headless gọi API Azure | `026fb7c`, `88fe92a`, `a855c67`, `c6e8ef6` (PR #9) |
| AI-016 | M1 | Claude Code | Code / Tests | Xử lý góp ý review PR #9, resolve conflict với `main` | Sửa: đổi D-69/D-70 thành D-71/D-72 | `dotnet test` 203/203, 0 skipped; `npm run build` | `a9e4137`, `54054aa`, `0406ba8` (PR #9) |
| AI-017 | M1 | Claude Code | Code / Tests | Phase 04B: màn Buildings–Rooms–Beds | Dùng nguyên | `npm run build`, `npm run lint`, `dotnet test` 203/203, 16 bước Edge headless (local) | `aefdf22` (PR #12) |
| AI-018 | M1 | Claude Code | Code / Tests | Xử lý góp ý review PR #12: đổi mã quyết định, thêm mục sidebar | Dùng nguyên | `dotnet test` 203/203; `npm run build`, `npm run lint`; kiểm sidebar 5 role (local) | `a5a5a29`, `0ade3e4` (PR #12) |
| AI-020 | M1 | Claude Code | Code | Issue #18: chuyển giao diện M1 và UI dùng chung sang tiếng Anh | Dùng nguyên | grep, `npm run lint`, `npm run build` | `4feac7e`, `1458a7b` (PR #19) |
| AI-021 | M1 | Claude Code | Code / Tests | Issue #18: dịch phần residents trên PR #16 | Dùng nguyên | `dotnet test` 279/279; `npm run lint`, `npm run build` | `887a919` (PR #16) |
| AI-001 | M2 | Claude | Planning | Tóm tắt đề SSI-05: vai trò, thực thể, BR, yêu cầu kỹ thuật, rubric | Dùng | Đối chiếu file đề gốc | — (không đổi code) |
| AI-002 | M2 | Claude | Design | Review 23 sequence diagram so với đề | Dùng tham khảo | Tự xem lại diagram | — (không đổi code) |
| AI-003 | M2 | Claude | Code | Xác định UC thuộc module Billing | Dùng | — | — (không đổi code) |
| AI-004 | M2 | Claude | Planning | Hỏi vị trí nút Refresh trong Visual Studio | Dùng | — | — (không đổi code) |
| AI-005 | M2 | Claude | Planning | Hỏi khái niệm Business Rule | Dùng | — | — (không đổi code) |
| AI-006 | M2 | Claude | Requirements | Viết SRS UC08 Manage Tariff | Dùng (bản nháp) | — | — (không đổi code) |
| AI-007 | M2 | Claude | Requirements | Viết tiếp SRS UC09–UC14 | Sửa: BR-26..28, 32..34 phải lấy theo file kế hoạch (AI-040) | Đối chiếu file kế hoạch 09/12 | — (không đổi code) |
| AI-008 | M2 | Claude | Requirements | Góp ý tiêu đề tài liệu SRS | Dùng | — | — (không đổi code) |
| AI-009 | M2 | Claude | Planning | Hỏi làm xác thực/phân quyền hay chức năng trước | Dùng | — | — (không đổi code) |
| AI-010 | M2 | Claude | Code | Xin quy tắc đặt tên khi viết code | Dùng | — | — (không đổi code) |
| AI-011 | M2 | Claude | Planning | Áp dụng project mẫu của giảng viên | — | — | — (không đổi code) |
| AI-012 | M2 | Claude | Planning | Đọc project mẫu EquipmentManagement | Dùng tham khảo | — | — (không đổi code) |
| AI-013 | M2 | Claude | Planning | Hỏi mẫu có áp dụng cho Tariff; yêu cầu áp vào project | Bác bỏ: Tiến từ chối cấp quyền lần đầu | — | — (không đổi code) |
| AI-014 | M2 | Claude | Code | Áp dụng phần phù hợp của mẫu | Bác bỏ: viết lại theo quy ước nhóm (AI-022) | Đối chiếu code nhóm đã merge | — (không đổi code) |
| AI-015 | M2 | Claude | AI-Usage | Hỏi điểm cải tiến mà vẫn giữ cấu trúc mẫu | Dùng tham khảo | — | — (không đổi code) |
| AI-016 | M2 | Claude | Planning | Hỏi điểm tối ưu hơn mẫu | Dùng tham khảo | — | — (không đổi code) |
| AI-017 | M2 | Claude | Code | Yêu cầu làm từng use case | Sửa cách làm của AI: làm từng UC (D-17) | — | — (không đổi code) |
| AI-018 | M2 | Claude | Planning | Hỏi đặt file Tariff ở project nào | Sai: repo không có Domain; sửa sau khi đọc repo (AI-021) | Đọc cấu trúc repo | — (không đổi code) |
| AI-019 | M2 | Claude | Code | Bắt đầu UC08 | Dùng | git status | — (không đổi code) |
| AI-020 | M2 | Claude | Planning | Xác nhận đã git pull | Dùng | git log | — (không đổi code) |
| AI-021 | M2 | Claude | Code | Đọc toàn bộ code mới trước khi viết | Dùng | — | — (không đổi code) |
| AI-022 | M2 | Claude | Code | Làm UC08 theo quy ước nhóm trên nhánh mới | Sửa: đổi tên nhánh thành nguyentien/Tariff (D-18) | Build + test (AI-030, AI-036) | a35ff2a (PR #2) |
| AI-023 | M2 | Claude | Review | Tạo tác vụ tự động review PR | Dùng | — | — (không đổi code) |
| AI-024 | M2 | Claude | Planning | Lập kế hoạch đến 17/12 | Dùng | — | — (không đổi code) |
| AI-025 | M2 | Claude | AI-Usage | Trình bày lại prompt log | Dùng | — | — (không đổi code) |
| AI-026 | M2 | Claude | Planning | Đề nghị viết lại câu chữ prompt gốc | Tiến chấp nhận giữ nguyên văn | — | — (không đổi code) |
| AI-027 | M2 | Claude | AI-Usage | Tạo file tổng hợp prompt log | Dùng | — | — (không đổi code) |
| AI-028 | M2 | Claude | Code | Hỏi màn hình commit của GitHub Desktop | Dùng | — | a35ff2a (PR #2) |
| AI-029 | M2 | Claude | Code | Hỏi bước tiếp theo | Dùng | — | a35ff2a (PR #2) |
| AI-030 | M2 | Claude | Code | Báo kết quả build | Dùng | dotnet build: thành công | a35ff2a (PR #2) |
| AI-031 | M2 | Claude | Code | Hỏi việc nào cần bàn với nhóm | Dùng | — | a35ff2a (PR #2) |
| AI-032 | M2 | Claude | Planning | Hỏi về file .env | Dùng | — | a35ff2a (PR #2) |
| AI-033 | M2 | Claude | Code | Làm theo hướng dẫn .env của M1 | Dùng | — | a35ff2a (PR #2) |
| AI-034 | M2 | Claude | Planning | Báo tiến độ | Dùng | — | a35ff2a (PR #2) |
| AI-035 | M2 | Claude | Code | Báo kết quả tạo migration | Dùng | Đọc file migration | a35ff2a (PR #2) |
| AI-036 | M2 | Claude | Code | Báo kết quả test | Dùng | dotnet test: 19/19 pass | a35ff2a (PR #2) |
| AI-037 | M2 | Claude | AI-Usage | Thiết lập quy trình ghi log AI (agent prompt + agent ghi-log) | Dùng | Đọc lại phần đầu file log | a35ff2a (PR #2) |
| AI-038 | M2 | Claude | Code | Review UC08 | Chờ Tiến quyết định sửa | Chỉ đọc code, không build | a35ff2a (PR #2) |
| AI-039 | M2 | Claude | Review | Tổ chức 3 agent: prompt, review, ghi-log | Tiến chốt tạm 3 agent | — | a35ff2a (PR #2) |
| AI-040 | M2 | Claude | Code | Đọc kế hoạch triển khai của nhóm | Dùng | Đối chiếu code với kế hoạch | — (không đổi code) |
| AI-041 | M2 | Claude | AI-Usage | Hỏi trách nhiệm với AuditLog | Dùng | — | — (không đổi code) |
| AI-042 | M2 | Claude | Planning | Xác nhận vai trò | Dùng | — | — (không đổi code) |
| AI-043 | M2 | Claude | Planning | Kiểm tra tiến độ D1 | Dùng | Đối chiếu lịch mục 11.4 | — (không đổi code) |
| AI-044 | M2 | Claude | AI-Usage | Hỏi cách làm gói AI-Usage | Dùng | — | — (không đổi code) |
| AI-045 | M2 | Claude | Planning | Đặt quy tắc ghi quyết định | Dùng | Đọc lại DECISIONS.md | a35ff2a (PR #2) |
| AI-046 | M2 | Claude | Code | Viết mô tả commit/PR UC08 | Dùng | — | a35ff2a (PR #2) |
| AI-047 | M2 | Claude | Code | Liệt kê việc quan trọng trước khi commit | Dùng | — | — (không đổi code) |
| AI-048 | M2 | Claude | AI-Usage | Rà soát thư mục AI-Usage | Dùng (chốt ở AI-052) | Quét log không có secret | 740c0ad |
| AI-049 | M2 | Claude | Code | Lập kế hoạch ngày 10/12 | Dùng | — | 740c0ad |
| AI-050 | M2 | Claude | Planning | Hỏi Claude Code có tự ghi log/quyết định | Dùng | — | 740c0ad |
| AI-051 | M2 | Claude | Planning | Tạo CLAUDE.md cục bộ | Dùng | git check-ignore CLAUDE.md | 740c0ad |
| AI-052 | M2 | Claude | AI-Usage | Chốt 5 quyết định về gói AI-Usage | Dùng | Đọc lại cấu trúc thư mục | 740c0ad |
| AI-053 | M2 | Claude | Code | Entity + config UtilityReading, Invoice, InvoiceLine, Payment; nháp XSD | Chờ Tiến duyệt | XSD kiểm bằng lxml; chưa build | 6455ff0 (PR #3) |
| AI-054 | M2 | Claude | Review | Phân tích review PR #2 của M1 | Chốt ở AI-055 | Đối chiếu kế hoạch mục 4 | b134564 (PR #2) |
| AI-055 | M2 | Claude | Code | Sửa PR #2 điểm 1–4, 6–7; tách nhánh Billing | Dùng | Chờ build + test | b134564 (PR #2) |
| AI-056 | M2 | Claude | Tests | Sửa 3 điểm Tiến review: FixedTimeProvider, ThenBy(Id), test 409 | Tiến sửa gợi ý AI (AI-055) | Chờ build + test | 16843a8 (PR #2) |
| AI-057 | M2 | Claude | Planning | PR #2 đã merge, cập nhật trạng thái | — | git log origin/main | — (merge 9a8a905) (PR #2) |
| AI-058 | M2 | Claude | Code | Dựng lại nhánh feat/billing-entities trên main mới | Dùng | git diff; chờ build + test | 6455ff0 (PR #3) |
| AI-059 | M2 | Claude | Code | Sửa pattern staffCode trong XSD; viết mô tả PR #3 | Tiến sửa gợi ý AI (AI-053) | lxml: ST001 pass, MS001 chặn | 0104717 (PR #3) |
| AI-060 | M2 | Claude | Tests | Sửa góp ý PR #3: BR-18, EmbeddedResource XSD, test ràng buộc DB | Tiến góp ý; điểm 5 chờ quyết | Chờ build + test | 0104717 (PR #3) |
| AI-061 | M2 | Claude | Design | Chốt giữ Invoice.ResidentId/RoomId làm ảnh chụp | Dùng | — | 0104717 (PR #3) |
| AI-062 | M2 | Claude | Review | Review PR #5 của M1 | Dùng (approve + comment) | git diff | — (PR #5) |
| AI-063 | M2 | Claude | Code | UC09 Readings API + test BR-18 → BR-24 | Chờ duyệt thiết kế | Chờ build + test | 1fa9b28 (PR #6) |
| AI-064 | M2 | Claude | Tests | Kết quả test UC09; soạn commit + PR | Dùng | dotnet test 57/57, 0 skipped | 1fa9b28 (PR #6) |
| AI-065 | M2 | Claude | Review | Review PR #7 của M1 | Chờ Tiến quyết | git diff | — (PR #7) |
| AI-066 | M2 | Claude | AI-Usage | Comment review PR #7; đổi cấu trúc log theo M1.md | Chờ Tiến xem lại | git log -S theo mã AI | chưa commit |
| AI-067 | M2 | Claude | Code | Sửa PR #6 theo review M1: ReadingDate tương lai, sort 400, detail, escape LIKE | Sửa (M1 phát hiện lỗi code AI-063) | Chờ build + test | chưa commit (PR #6) |
| AI-068 | M2 | Claude | Code | Gỡ conflict PR #6 sau PR #7; đổi D-59 → D-60 | Dùng | Không còn file conflict; chờ build + test | 8d1de4d (PR #6) |
| AI-069 | M2 | Claude | Code | Sửa theo re-review PR #6: giữ ReaderId gốc (D-61), detail không lặp mã BR, test nửa đêm VN | Sửa | Chờ build + test | chưa commit (PR #6) |
| AI-M3-001 | Khánh Vũ (M3) | Antigravity (Gemini) | Planning / Design | Đọc `ke_hoach.md`, kiểm tra SDK & Docker, trích xuất UI spec từ prototype (`ui_spec_khanh_vu.md`) | Dùng | `docker exec dorm-db pg_isready`, `dotnet test` 19/19, Swagger `200 OK` | `feat/service-shared-kit` |
| AI-M3-002 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Database | Backend Shared Kit (`PagedResult`, `QueryParams`, `GlobalExceptionHandler`), 4 entity Service, `AuditSaveChangesInterceptor`, migration `M3_ServiceAndAudit` | Sửa: tách `ICurrentUserAccessor`, cơ chế 2 pha PK & chặn sửa `AuditLog` (`BR-41`) | `dotnet ef database update`, 4 bảng Postgres, `dotnet test` 23/23 | `7a6141e` |
| AI-M3-003 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / API | Repairs API (`BR-36`→`BR-40`), AuditLog API & `ServiceSeed` | Sửa: flush `old.IsCurrent=false` trước khi insert mới; sửa `SwaggerContractTests` (`BeEquivalentTo`) | `dotnet build` 0 lỗi, `dotnet test` 27/27 | `e876e69` |
| AI-M3-004 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Tests | Dashboard API (4 endpoint aggregate) & 39 Unit/Integration Tests | Sửa: tách `ReportCalculations`, sửa literal `100` → `100.0`, nối Billing thật | `dotnet test` 66/66 pass | `ae4f415`, `99caf88` |
| AI-M3-005 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Frontend | Khung Frontend dùng chung (`dorm-web`: `MainLayout`, `AuthContext`, `RoleGuard`, Shared Components) | Bác bỏ giao diện Login 1 card, yêu cầu làm lại 2 cột split-screen khớp prototype | `npm run build` 0 lỗi, kiểm chứng live 7/7 bước trên Chrome | `21a347c` |
| AI-M3-006 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Frontend | 3 màn hình FE (`Repairs`, `Dashboard`, `Audit Log`) & E2E | Sửa: thêm 2 endpoint lookup, thêm `AbnormalUsage` vào `appsettings.json`, sửa `destroyOnHidden` | `npm run build` 0 lỗi, E2E 5/5 bước (42/42 HTTP `200`/`201`) | `21a347c`, `baadeee` |
| AI-M3-007 | Khánh Vũ (M3) | Antigravity (Gemini) | Tests / Docs | Postman Collection (`38` requests), bản thảo báo cáo M3 & gói `AI-Usage` | Rà soát không chứa secret (`D-15`) | Validate JSON, `dotnet test`, `npm run build` pass | `91527a6`, `c6e4138` |
| AI-070 | M2 | Claude | Code, Test | UC10 import XML: XSD → BR → 1 transaction, 10 test; sửa lỗi mất xs:unique | Sửa rồi dùng (D-65 → D-68) | dotnet test | chưa commit |
| AI-071 | M2 | Claude | Code, Test | Sửa theo review PR #8: batch lookup, 500 dòng, savepoint, IFormFile?, XSD eager, 7 test | Sửa | Chờ build + test | chưa commit (PR #8) |
| AI-072 | M2 | Claude | Code | Review PR #9 (M1): form đăng ký, deploy Pages | Dùng (M1 đổi sang D-71/D-72) | git diff | — (PR #9) |
| AI-073 | M2 | Claude | Code, Test | UC12 sinh hóa đơn BR-25 → BR-31, test kiểm tay A101 | Dùng (D-73, D-74) | dotnet test: 7 test DB + 6 case DaysIn, A101 khớp | 1669d72 (PR #11) |
| AI-074 | M2 | Claude | Code, Test | UC13 hủy hóa đơn, UC14 thanh toán, GET invoices/payments | Dùng (D-75 → D-77) | dotnet test: 7 test DB + 10 case validator | c687fce (PR #13) |
| AI-075 | M2 | Claude | Code, Test | Sửa theo review PR #11: gỡ AI-072 trùng, D-78 phần lẻ + test, 7 case test API | Sửa | dotnet test xanh, CI xanh | 50aebd9 (PR #11) |
| AI-076 | M2 | Claude | Code | Review PR #12 (M1): màn Buildings–Rooms–Beds | Dùng (M1 đổi sang D-79/D-80) | git diff | — (PR #12) |
| AI-077 | M2 | Claude | Code, Test | Sửa theo review PR #13: khóa dòng khi hủy, thứ tự BR-34/BR-33, test song song + API | Sửa | dotnet test xanh, CI xanh | 410bad6 (PR #13) |
| AI-078 | M2 | Claude | Test | Re-review PR #11: điền log AI-075, VietnamTime trong test API, test sinh song song | Sửa | Chờ build + test | chưa commit (PR #11) |
| AI-079 | M2 | Claude | Code, Test | Gỡ conflict PR #13 sau #11; re-review: IsOverdue, PaidAt offset, test HTTP happy path | Sửa | Chờ build + test | 5373c83 (PR #13) |
| AI-080 | M2 | Claude | Code | Re-review PR #12 (M1): đổi số D-79/D-80, sidebar | Dùng (approve) | git diff | — (PR #12) |
| AI-019 | M1 | Claude | Code, Test | Phase 05: đăng ký, Residents API (BR-07 → BR-10), tab Residents | Dùng (D-82 → D-87) | dotnet test 279/279, npm run build, luồng trên Edge headless (local) | 4bf7a81, 34a6b2c |
| AI-081 | M2 | Claude | Code, Test | UC11 export XML + kiểm XSD, 4 file mẫu, nới XSD theo D-52 | Dùng (D-81) | lxml validate mẫu; dotnet test pass (sau sửa CS1503) | a09ec8a (PR #15) |
| AI-082 | M2 | Claude | Docs | Sửa theo review PR #15: thêm D-81 vào DECISIONS | Sửa | git diff | a9b6ad7 (PR #15) |
| AI-083 | M2 | Claude | Code, Test | Re-review PR #15: test xuất → nhập lại, báo rõ phòng thiếu StaffCode, README tariff | Sửa | Chờ build + test | chưa commit (PR #15) |
| AI-022 | M1 | Claude Code | Code / Tests | Sửa theo review PR #16: đổi mã quyết định, hợp đồng Terminated, 401 khi thiếu `sub` | [CẦN BỔ SUNG] | `dotnet test` 299/299; `npm run build`, `npm run lint` | `bb4b005`, `b2e7317`, `a8a3b0f` (PR #16) |
| AI-024 | M1 | Claude Code | Code / Tests | Review PR #23: `RepairService` tính hợp đồng Terminated còn giữ giường (D-90) | [CẦN BỔ SUNG] | `dotnet test` (Docker bật) | `fd893ae` (PR #23) |
| AI-084 | M2 | Claude | Code | Review PR #16 (M1): Residents API, đăng ký, tab Residents | Dùng (approve ở re-review) | git diff | — (PR #16) |
| AI-085 | M2 | Claude | Code | Review PR #19 (M1): giao diện tiếng Anh (issue #18) | Dùng (approve) | git diff | — (PR #19) |
| AI-086 | M2 | Claude | Code | Issue #18: subtitle Billing + message API Billing sang tiếng Anh | Dùng (D-88) | grep; dotnet test xanh, CI xanh | 76117e8 (PR #20) |
| AI-087 | M2 | Claude | Code, Test | BillingSeed: tariff, cư dân/hợp đồng demo, chỉ số 06–11/2026, hóa đơn + thanh toán; test kiểm tay A101 | Dùng (D-89) | dotnet test không lỗi | 2d2f48f (PR #21) |
| AI-088 | M2 | Claude | Code | Giao diện Billing: /readings (chỉ số, XML, tariff), /invoices (sinh, chi tiết, thanh toán, hủy), /my-dorm | Dùng | tsc, vite build, oxlint; thử trình duyệt theo PR #24 | 7cc01b8 (PR #24) |
| AI-089 | M2 | Claude | Code | Sửa theo review PR #21: D-89, kiểm kết quả service, idempotent theo giai đoạn, try/catch, chọn giường trống | Sửa | dotnet test xanh | 89cb1ff (PR #21) |
| AI-090 | M2 | Claude | Code | Re-review PR #16 (M1): đổi số D-82 → D-87, TerminatedAt khi Inactive, 401 thiếu sub | Dùng (approve) | git diff | — (PR #16) |
| AI-091 | M2 | Claude | Code | Review PR #20: title BillingProblem theo Shared kit, điền log AI-084 → AI-086 | Sửa | CI xanh | a42091a, 115ffea (PR #20) |
| AI-092 | M2 | Claude | Code | Gỡ conflict PR #20 sau PR #16 (DECISIONS, tool-register) | Sửa | Chờ build + test | chưa commit (PR #20) |
| AI-093 | M2 | Claude | Code | Re-review PR #21: gỡ conflict sau PR #16, thanh toán seed theo từng hóa đơn, sinh lại sau hủy, không nuốt hủy tác vụ | Sửa | Chờ build + test | chưa commit (PR #21) |
| AI-094 | M2 | Claude | Code | Review PR #23 (M1): Contracts API, exclusion constraint, D-90 → D-93 | Chờ quyết định | git diff | — (PR #23) |
| AI-095 | M2 | Claude | Code | Re-review PR #23 (M1): RepairService theo D-90, chờ xác nhận BTREE_GIST trên Azure | Chờ quyết định | git log, git show | — (PR #23) |
| AI-096 | M2 | Claude | Code | Sửa theo review PR #24: tải XML trên Firefox/Safari, Cash bỏ mã giao dịch, debounce, phạm vi My dorm | Sửa | tsc, oxlint; chờ thử trình duyệt | chưa commit (PR #24) |
| AI-097 | M2 | Claude | Docs | Gói AI-Usage phần M2: timeline, output evaluation, human verification (kiểm tay A101), contribution map | Dùng | Đối chiếu log M2 + PR; M1 review | 6ebabca (PR #25) |
| AI-098 | M2 | Claude | Code | Re-review PR #23 lần 3: M1 đã gỡ conflict, đề xuất approve kèm xác nhận BTREE_GIST | Dùng (PR #23 merge) | git log, CI | — (PR #23) |
| AI-099 | M2 | Claude | Docs | Sửa theo review PR #25: giao diện chưa kiểm tay lại, nguồn BTREE_GIST/đóng băng, cột phát hiện bởi | Sửa | Đối chiếu log + GitHub | chưa commit (PR #25) |
| AI-100 | M1 | Claude Code | Code / Tests | Phase 07: tab Contracts, HousingSeed đầy đủ | Dùng | `dotnet test` 335/335, `npm test`, Edge headless (local) | `9e2c9eb`, `bb90012` (PR #26) |
| AI-101 | M2 | Claude | Code | Review PR #26 (M1): tab Contracts, seed demo Housing dùng chung tài khoản với BillingSeed | Chờ quyết định | git diff, CI | — (PR #26) |
| AI-102 | M1 | Claude Code | Code / Tests | Phase 08: ma trận phân quyền M1, hợp đồng ở chi tiết phòng, E2E local, README chạy local | Dùng | `dotnet test` 489/489, chạy thử local, clone sạch | 8a4b7ce, 7e4bc65, e95cbe5 |
| AI-103 | M2 | Claude | Code | Sửa trắng trang khi import XML lỗi: đọc errors[] từ fieldErrors, errorText luôn trả chuỗi | Sửa | tsc, oxlint; M1 review | a2ea87f (PR #29) |
| AI-104 | M2 | Claude | Code | Review PR #28 (M1): ma trận phân quyền, E2E local; gỡ conflict tool-register | Dùng (PR #28 merge) | git diff | — (PR #28) |
| AI-105 | M2 | Claude | Code | Sửa theo review PR #29: gỡ conflict log sau PR #27/#28, điền AI-103/104, bỏ comment thừa | Sửa | tsc, oxlint không lỗi | chưa commit (PR #29) |
| AI-106 | M1 | Claude Code | Tests / Docs | Phase 09: test theo BR, Postman, Swagger | Dùng | `dotnet test` 492/492, Newman 119/119 trên Azure | `4355d2b`, `4121a1c`, `203e297`, `f1bf498`, `decf98a`, `51c66db`, `99852bc` (PR #31) |
| AI-107 | M1 | Claude Code | Docs | Phase 10: sơ đồ kiến trúc ASCII, gói AI-Usage M1 | Sửa: bỏ chương báo cáo, `DEFENSE-NOTES.md` và Mermaid | Đối chiếu code, log và git | `25d729b` |
| AI-108 | M1 | Claude Code | Docs | Phase 10: README thành trang giới thiệu sản phẩm | Dùng | Script kiểm link, D-xx, lệnh cũ; dựng Mermaid | `18f9522` |
| AI-109 | M1 | Claude Code | Docs | Phase 10: chuyển ARCHITECTURE.md sang tiếng Anh | Dùng | `git diff`, kiểm link | `da40f4b` |
| AI-111 | M2 | Claude | Test / Code | Kiểm thử giao diện Billing; sửa `IsCurrent` tariff theo ngày, validate ô thanh toán và ô giá | Sửa (Tiến sửa nhận định R6 và cách dọn dữ liệu) | tsc, oxlint, dotnet test pass | 38443c6, 3726640 (PR #43) |
| AI-112 | M2 | Claude | Code | Sửa issue #38 (chữ thừa màn đăng ký) và #41 (Open repairs đếm đơn đang mở hiện tại) | Sửa (Tiến chọn cách A, cần M3 duyệt) | tsc, oxlint; dotnet test 493/493 (lần 1 492/493) | aea2300, 9958889 (PR #45) |
| AI-113 | M2 | Claude | Code / Docs | Sửa theo review PR #43: nhãn Upcoming cho tariff, tách nguyên nhân R6/AI-103, D-98 | Sửa (M1 phát hiện AI-111 sửa thiếu) | tsc, oxlint | 1edf3cf (PR #43) |
| AI-114 | M2 | Claude | Code / Docs | Sửa theo review PR #45: nhãn "now" trên dashboard, D-99, test kỳ hiện tại; gỡ conflict log | Sửa | tsc, oxlint, dotnet test pass | e1410f9 (PR #45) |
| AI-117 | M2 | Claude | Code | Review PR #47 (bỏ Bed, lệch đề, trùng D-98/D-99) và PR #48 | Chờ quyết định | git diff, đối chiếu đề | — (PR #47, #48) |
| AI-118 | M2 | Claude | Docs | Dàn ý phần 07 Reflection của M2 | Dùng (Tiến tự viết) | Đối chiếu log | — |
| AI-119 | M2 | Claude | Tests | Test API Billing (tariffs, readings, export) và collection Postman Billing | Dùng | dotnet test pass; Postman chưa chạy Newman | 427f4bc, 27a281a |
| AI-M3-009 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Bugfix | Sửa lỗi đè bộ đếm chữ `ConfirmModal` (#17), dịch chuỗi hiển thị M3/Shared Kit/ServiceSeed & Postman sang tiếng Anh (#18), cập nhật D-88 theo review PR #22 | Dùng (kiểm soát phạm vi không đụng Housing/Billing) | Quét 0 chuỗi tiếng Việt; `dotnet test` pass (0 fail); `npm run build` xanh; CI xanh | `eced160`, `fcfbb7f` (PR #22) |
| AI-M3-010 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Bugfix | Gỡ conflict sau PR #31/#33/#36 và sửa Issue #34 trên `DashboardPage`: bảng top 5 hóa đơn quá hạn gọi `billingApi.invoices` (chặn 403 cho Staff) và mặc định `toMonth` = tháng trước | Dùng (giữ toàn bộ cải tiến PR #36 của M1) | `npm run build` xanh, `npm run lint` 0 error, `dotnet test` pass | `fad9d74` (PR #22) |
| AI-M3-011 | Khánh Vũ (M3) | Antigravity (Gemini) | Code / Bugfix | Sửa Issue #37 (bỏ panel quảng cáo/chữ thừa ở `LoginPage`, giữ card đăng nhập/đăng ký gọn ở giữa) và Issue #40 (sửa tràn khung `Repair status distribution` trên `DashboardPage` và chống tràn bảng/card ở `RepairsPage`) | Dùng | `npm run build` xanh, chụp kiểm chứng 2 ảnh thật qua Chrome headless | `378a679` |
| AI-117 | M1 | Claude Code | Code / Deployment | Script SQL dọn dữ liệu Postman trên DB demo (có ROLLBACK mặc định, pre-check) + docs/ops/README.md | [CẦN BỔ SUNG] | Chạy thử trên PostgreSQL 16 tạm: đếm trước/sau, chạy lần 2, ca lỗi có hóa đơn tham chiếu | chưa commit |

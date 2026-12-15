# Phân quyền thực tế của endpoint M2, M3 (chạy local, 2026-12-15)

"qua (mã)" = đã qua phân quyền; request dùng id không tồn tại hoặc body rỗng nên không ghi dữ liệu. 25 endpoint của M1 được kiểm bằng `Dorm.Tests/Housing/PermissionMatrixTests.cs`.

Ma trận phân quyền của kế hoạch nhóm (mục 4) không có trong repo, nên bảng này ghi hành vi thực tế để M2, M3 tự đối chiếu. Riêng `POST /api/readings/import` được gửi JSON nên trả 415 ở mọi cột; gửi lại bằng multipart thì anonymous 401, resident/finance/manager 403.

| Endpoint | anonymous | admin | resident | staff | finance | manager |
|---|---|---|---|---|---|---|
| GET /api/audit-logs | 401 | qua (200) | 403 | 403 | 403 | qua (200) |
| GET /api/dashboard/summary | 401 | qua (200) | 403 | qua (200) | qua (200) | qua (200) |
| GET /api/dashboard/by-building | 401 | qua (200) | 403 | qua (200) | qua (200) | qua (200) |
| GET /api/dashboard/monthly | 401 | qua (200) | 403 | qua (200) | qua (200) | qua (200) |
| GET /api/dashboard/abnormal-usage | 401 | qua (200) | 403 | qua (200) | qua (200) | qua (200) |
| GET /api/invoices | 401 | qua (200) | qua (200) | 403 | qua (200) | qua (200) |
| GET /api/invoices/{id} | 401 | qua (404) | qua (404) | 403 | qua (404) | qua (404) |
| POST /api/invoices/generate | 401 | 403 | 403 | 403 | qua (400) | 403 |
| POST /api/invoices/{id}/cancel | 401 | 403 | 403 | 403 | qua (400) | 403 |
| POST /api/invoices/{id}/payments | 401 | 403 | 403 | 403 | qua (400) | 403 |
| GET /api/payments | 401 | 403 | 403 | 403 | qua (200) | 403 |
| GET /api/readings | 401 | qua (200) | 403 | qua (200) | qua (200) | qua (200) |
| POST /api/readings | 401 | qua (400) | 403 | qua (400) | 403 | 403 |
| GET /api/readings/{id} | 401 | qua (404) | 403 | qua (404) | qua (404) | qua (404) |
| PUT /api/readings/{id} | 401 | qua (400) | 403 | qua (400) | 403 | 403 |
| POST /api/readings/import | qua (415) | qua (415) | qua (415) | qua (415) | qua (415) | qua (415) |
| GET /api/readings/export | 401 | qua (400) | 403 | qua (400) | qua (400) | 403 |
| GET /api/repairs | 401 | qua (200) | qua (200) | qua (200) | 403 | qua (200) |
| POST /api/repairs | 401 | qua (400) | qua (400) | 403 | 403 | 403 |
| GET /api/repairs/{id} | 401 | qua (404) | qua (404) | qua (404) | 403 | qua (404) |
| POST /api/repairs/{id}/assign | 401 | qua (400) | 403 | 403 | 403 | 403 |
| PATCH /api/repairs/{id}/status | 401 | qua (400) | qua (400) | qua (400) | 403 | 403 |
| GET /api/repairs/assignable-staff | 401 | qua (200) | 403 | 403 | 403 | 403 |
| GET /api/repairs/available-rooms | 401 | qua (200) | qua (200) | 403 | 403 | 403 |
| GET /api/tariffs | 401 | qua (200) | 403 | qua (200) | qua (200) | qua (200) |
| POST /api/tariffs | 401 | 403 | 403 | 403 | qua (400) | 403 |
| GET /api/tariffs/{id} | 401 | qua (404) | 403 | qua (404) | qua (404) | qua (404) |
| PUT /api/tariffs/{id} | 401 | 403 | 403 | 403 | qua (400) | 403 |

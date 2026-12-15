# Kiến trúc hệ thống — Dormitory and Maintenance Request Management (SSI-05)

Tài liệu mô tả code trên `main` tại thời điểm viết. Quyết định thiết kế nằm ở [DECISIONS.md](DECISIONS.md), mẫu CRUD ở [CRUD-PATTERN.md](CRUD-PATTERN.md).

## 1. Toàn cảnh

```text
+---------------------------+
|  Trình duyệt              |
|  React SPA (HashRouter)   |<---- tải file tĩnh ---- GitHub Pages
|  TanStack Query + Axios   |
+-------------+-------------+
              |
              | HTTPS, JSON/XML, header "Authorization: Bearer <JWT>"
              v
+---------------------------------------------+
|  Azure App Service (Linux, Japan East)      |
|  ASP.NET Core Web API (.NET 10)             |
|                                             |
|  Controllers -> Services -> AppDbContext    |
+-------------+-------------------------------+
              |
              | Npgsql (EF Core 10)
              v
+---------------------------------------------+
|  Azure Database for PostgreSQL              |
|  Flexible Server                            |
+---------------------------------------------+
```

Chạy local: API ở cổng 5074, Vite ở cổng 5173 (proxy `/api`), PostgreSQL 16 trong Docker Compose.

## 2. Các project của backend

```text
+----------------+     +-------------------+     +----------------------+
|  Dorm.Api      |     |  Dorm.Application |     |  Dorm.Infrastructure |
|  Controllers   |---->|  Services         |---->|  Entities            |
|  Program.cs    |     |  DTOs             |     |  Configurations      |
|  Auth, CORS,   |     |  Validators       |     |  AppDbContext        |
|  Swagger, XSD  |     |                   |     |  Migrations, Seed    |
+----------------+     +-------------------+     +----------------------+
         ^
         |
+----------------+
|  Dorm.Tests    |  xUnit, WebApplicationFactory, Testcontainers (PostgreSQL thật)
+----------------+
```

## 3. Module và chủ sở hữu

```text
                 Access + Housing (M1)   Billing (M2)          Service (M3)
                 ---------------------   -------------------   --------------------
Controllers      Auth, Buildings,        Tariffs, Readings,    Repairs, Dashboard,
                 Rooms, Beds,            Invoices, Payments    AuditLogs
                 Residents, Contracts
Màn hình web     features/housing        features/billing      features/service
                          |                       |                      |
                          +-----------------------+----------------------+
                                                  |
                                          AppDbContext (chung)
                                                  |
                                             PostgreSQL
```

Module không gọi service của nhau. Cần dữ liệu của module khác thì đọc bảng qua `DbContext`. Shared kit (M3) cung cấp phân trang, xử lý lỗi, CORS, Swagger và ghi audit.

## 4. Đường đi của một request

```text
request
   |
   v
Exception handler  (mọi exception -> ProblemDetails; 409 kèm "ruleCode")
   |
Swagger  (/swagger)
   |
HTTPS redirection
   |
CORS  (origin lấy từ cấu hình Cors:Origins)
   |
Authentication  (JWT: issuer, audience, chữ ký, thời hạn)
   |
Authorization  ([Authorize(Roles = ...)])
   |
Controller -> Service (FluentValidation + business rule) -> AppDbContext
                                                               |
                                              AuditSaveChangesInterceptor
                                                               |
                                                               v
                                                           PostgreSQL
```

`GET /health` trả 200 khi kết nối được DB, ngược lại 503.

Lúc khởi động: nạp XSD (lỗi thì app dừng), chạy migration nếu `Database:MigrateOnStartup` bật, rồi gọi lần lượt seed Access, Housing, Billing, Service.

## 5. Quan hệ dữ liệu chính

`1 ---< N` là quan hệ một-nhiều. Khóa ngoại giữa các bảng nghiệp vụ dùng `Restrict`.

```text
Building 1---< Room 1---< Bed 1---< Contract >---1 Resident 1---1 AspNetUsers
                |                      |             |
                |                      |             +---< MaintenanceRequest >---1 Room
                |                      |
                |                      +---< Invoice 1---< InvoiceLine >---1 UtilityReading
                |                                 |
                |                                 +---< Payment
                |
                +---< UtilityReading >---1 Tariff

MaintenanceRequest 1---< Assignment
MaintenanceRequest 1---< RequestStatusHistory
AspNetUsers        1---< AuditLog
```

- Một cư dân có đúng một tài khoản (`Resident.UserId` là duy nhất).
- Trạng thái "giường đang có người" và "hợp đồng Expired" không lưu trong DB, được tính từ ngày của hợp đồng theo giờ `Asia/Ho_Chi_Minh`.

## 6. Tạo hợp đồng (`POST /api/contracts`)

```text
Admin (web)                 API (ContractService)                     PostgreSQL
    |                              |                                       |
    |--- POST /api/contracts ----->|                                       |
    |                              |-- validate request (sai -> 400)       |
    |                              |-- BEGIN ----------------------------->|
    |                              |-- 1. Bed      FOR UPDATE ------------>|
    |                              |-- 2. Resident FOR UPDATE ------------>|
    |                              |-- 3. Room + Building FOR SHARE ------>|
    |                              |      không thấy Bed/Resident -> 404   |
    |                              |-- kiểm cư dân được phép ký            |
    |                              |-- BR-04 giường Maintenance            |
    |                              |-- BR-05 phòng/tòa nhà bị vô hiệu      |
    |                              |-- BR-11 giường trùng khoảng ngày ---->|
    |                              |-- BR-12 cư dân trùng khoảng ngày ---->|
    |                              |-- INSERT (chép giá thuê, BR-13) ----->|
    |                              |-- COMMIT ---------------------------->|
    |<-- 201 + Location -----------|                                       |
    |<-- 409 + ruleCode -----------|  (khi vi phạm rule)                   |
```

Hai khoảng ngày trùng nhau khi `S1 <= E2` và `S2 <= E1` (tính cả ngày đầu và ngày cuối). Hợp đồng đã Terminated vẫn giữ giường đến `EndDate` mới (D-90).

Chống tạo trùng khi có request đồng thời (BR-14) có hai lớp:

```text
Lớp 1: khóa dòng theo thứ tự cố định Bed -> Resident (tránh deadlock)
Lớp 2: exclusion constraint trong DB
         ex_contracts_bed_period       -> 409 BR-11
         ex_contracts_resident_period  -> 409 BR-12
       deadlock / serialization failure -> 409 BR-14
```

## 7. CI/CD

```text
Pull request ----> CI: backend (build + test), frontend (npm ci + build)
      |
      +----------> Secret scan
      |
   review + merge
      |
      v
main --+--> CI: backend, frontend --> deploy (publish -> App Service -> /health)
       |
       +--> Deploy frontend (khi dorm-web/ đổi): test + build -> GitHub Pages
```

- Job `deploy` chỉ chạy khi push vào `main`, nên PR không chạm tới secret deploy.
- `ci.yml` bỏ qua thay đổi chỉ nằm trong `docs/**` hoặc file `.md`.
- Secret nằm ở GitHub Secrets và App Service Application settings, không nằm trong repo.

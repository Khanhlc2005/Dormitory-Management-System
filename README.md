# Dormitory-Management-System
Full-stack Dormitory &amp; Maintenance Request Management System built with ASP.NET Core, PostgreSQL, and React. Supports RBAC, automated prorated utility billing, XML/XSD batch import/export, repair workflows, and analytics.

## Chạy local

Cần .NET 10 SDK trở lên, Node 22 trở lên và Docker.

1. Sao chép `.env.example` thành `.env`, điền `POSTGRES_PASSWORD`, rồi chạy `docker compose up -d db`.
2. Đặt cấu hình bằng user-secrets (không commit; thay các giá trị trong `<...>`):

   ```bash
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=dorm;Username=dorm;Password=<POSTGRES_PASSWORD>" --project Dorm.Api
   dotnet user-secrets set "Jwt:Key" "<chuỗi ngẫu nhiên từ 32 ký tự>" --project Dorm.Api
   dotnet user-secrets set "Database:MigrateOnStartup" "true" --project Dorm.Api
   dotnet user-secrets set "Seed:Enabled" "true" --project Dorm.Api
   dotnet user-secrets set "Seed:DemoPassword" "<mật khẩu có chữ hoa, chữ thường, số, ký tự đặc biệt>" --project Dorm.Api
   # Tùy chọn: dữ liệu demo đầy đủ
   dotnet user-secrets set "Seed:HousingDemo" "true" --project Dorm.Api
   dotnet user-secrets set "Seed:BillingDemo" "true" --project Dorm.Api
   ```

3. Backend: `dotnet run --project Dorm.Api` → Swagger tại http://localhost:5074/swagger.
4. Frontend: `cd dorm-web && npm ci && npm run dev` → http://localhost:5173 (Vite proxy `/api` sang cổng 5074).
5. Đăng nhập bằng `admin@`, `resident@`, `staff@`, `finance@` hoặc `manager@dorm.test` với `Seed:DemoPassword`.
6. Test: `dotnet test Dorm.sln` (cần Docker) và `cd dorm-web && npm test`.

## Deploy

- Backend: Azure App Service (Linux, .NET 10, region Japan East) + Azure Database for PostgreSQL Flexible Server (Japan East); resource group `rg-dorm-ssi05` ở Southeast Asia (DECISIONS D-46).
- URL backend: https://dorm-api-ssi05-cmh9hgc4cagsczb3.japaneast-01.azurewebsites.net — `/swagger`, `/health` (D-71).
- Frontend: GitHub Pages, `.github/workflows/frontend.yml` chạy khi merge vào `main` và `dorm-web/` thay đổi. Cần Settings → Pages → Source: GitHub Actions, Repository variable `VITE_API_URL` = URL backend, và `Cors__Origins__0` = `https://khanhlc2005.github.io` trên App Service.
- CI/CD: `.github/workflows/ci.yml` — PR chỉ build + test; merge vào `main` thì job `deploy` chạy.
- Cấu hình (App Service → Application settings, không commit): `ConnectionStrings__Default`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Seed__Enabled`, `Seed__DemoPassword`, `Seed__HousingDemo` (55 cư dân + hợp đồng demo, D-94), `Seed__BillingDemo` (D-89), `Database__MigrateOnStartup`, `Cors__Origins__0`.

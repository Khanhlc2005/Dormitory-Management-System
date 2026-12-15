# Dormitory-Management-System
Full-stack Dormitory &amp; Maintenance Request Management System built with ASP.NET Core, PostgreSQL, and React. Supports RBAC, automated prorated utility billing, XML/XSD batch import/export, repair workflows, and analytics.

## Deploy

- Backend: Azure App Service (Linux, .NET 10, region Japan East) + Azure Database for PostgreSQL Flexible Server (Japan East); resource group `rg-dorm-ssi05` ở Southeast Asia (DECISIONS D-46).
- URL backend: https://dorm-api-ssi05-cmh9hgc4cagsczb3.japaneast-01.azurewebsites.net — `/swagger`, `/health` (D-71).
- Frontend: GitHub Pages, `.github/workflows/frontend.yml` chạy khi merge vào `main` và `dorm-web/` thay đổi. Cần Settings → Pages → Source: GitHub Actions, Repository variable `VITE_API_URL` = URL backend, và `Cors__Origins__0` = `https://khanhlc2005.github.io` trên App Service.
- CI/CD: `.github/workflows/ci.yml` — PR chỉ build + test; merge vào `main` thì job `deploy` chạy.
- Cấu hình (App Service → Application settings, không commit): `ConnectionStrings__Default`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Seed__Enabled`, `Seed__DemoPassword`, `Seed__HousingDemo` (55 cư dân + hợp đồng demo, D-94), `Seed__BillingDemo` (D-89), `Database__MigrateOnStartup`, `Cors__Origins__0`.

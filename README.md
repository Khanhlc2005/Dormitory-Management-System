# Dormitory-Management-System
Full-stack Dormitory &amp; Maintenance Request Management System built with ASP.NET Core, PostgreSQL, and React. Supports RBAC, automated prorated utility billing, XML/XSD batch import/export, repair workflows, and analytics.

## Deploy

- Backend: Azure App Service (Linux, .NET 10, region Japan East) + Azure Database for PostgreSQL Flexible Server (Japan East); resource group `rg-dorm-ssi05` ở Southeast Asia (DECISIONS D-46).
- URL backend: https://dorm-api-ssi05.azurewebsites.net — `/swagger`, `/health`.
- CI/CD: `.github/workflows/ci.yml` — PR chỉ build + test; merge vào `main` thì job `deploy` chạy.
- Cấu hình (App Service → Application settings, không commit): `ConnectionStrings__Default`, `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`, `Seed__Enabled`, `Seed__DemoPassword`, `Database__MigrateOnStartup`, `Cors__Origins__0`.
